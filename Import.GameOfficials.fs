// Import.GameOfficials.fs
namespace AssignrImport.Import

open System
open System.Globalization
open System.IO
open System.Text.RegularExpressions
open AssignrImport.Core
open AssignrImport.Util

module GameOfficials =

    let private isHeader (cols: string list) =
        match cols with
        | gnum :: gdate :: gtime :: _ ->
            gnum.Equals("Game Number", StringComparison.OrdinalIgnoreCase)
            && gdate.Equals("Game Date", StringComparison.OrdinalIgnoreCase)
            && gtime.Equals("Game Time", StringComparison.OrdinalIgnoreCase)
        | _ -> false

    // "09/10/2025" + "07:50pm" -> DateTime local
    let private tryParseDate (s: string) =
        let fmts = [| "M/d/yyyy"; "MM/dd/yyyy" |]
        let mutable dt = Unchecked.defaultof<DateTime>

        if DateTime.TryParseExact(s, fmts, CultureInfo("en-US"), DateTimeStyles.None, &dt) then
            Some dt
        else
            None

    let private tryParseTime (s: string) =
        // accept "07:50pm", "7:50 PM", "19:50"
        let fmts = [| "h:mmtt"; "hh:mmtt"; "h:mm tt"; "hh:mm tt"; "H:mm" |]
        let v = s.Replace(" ", "").ToLowerInvariant()
        let mutable tm = Unchecked.defaultof<DateTime>

        if DateTime.TryParseExact(v, fmts, CultureInfo("en-US"), DateTimeStyles.NoCurrentDateDefault, &tm) then
            Some tm.TimeOfDay
        else
            None

    let private genderFromText (s: string) : Gender =
        if String.IsNullOrWhiteSpace s then
            Gender.Unknown
        else
            let t = s.Trim().ToLowerInvariant()

            if t.StartsWith("boys") || t.StartsWith("men") || t = "male" then
                Gender.Boys
            elif t.StartsWith("girls") || t.StartsWith("women") || t = "female" then
                Gender.Girls
            elif t.StartsWith("coed") then
                Gender.Coed
            else
                Gender.Unknown

    let private genderFromLevel (s: string) : Gender =
        if String.IsNullOrWhiteSpace s then
            Gender.Unknown
        else
            let t = s.Trim().ToLowerInvariant()

            if Regex.IsMatch(t, @"^\s*b\s*[-\s]") || t.Contains("boys") || t.Contains("men") then
                Gender.Boys
            elif Regex.IsMatch(t, @"^\s*g\s*[-\s]") || t.Contains("girls") || t.Contains("women") then
                Gender.Girls
            elif t.Contains("coed") then
                Gender.Coed
            else
                Gender.Unknown

    let private genderOf (genderText: string) (levelText: string) : Gender =
        let fromGender = genderFromText genderText
        let fromLevel = genderFromLevel levelText

        match fromGender with
        | Gender.Boys
        | Gender.Girls -> fromGender
        | Gender.Coed ->
            match fromLevel with
            | Gender.Boys
            | Gender.Girls -> fromLevel
            | _ -> Gender.Coed
        | Gender.Unknown ->
            match fromLevel with
            | Gender.Unknown -> Gender.Unknown
            | other -> other

    let private ageGroupOf (ageText: string) (levelText: string) : AgeGroup =
        // Combine both fields since some exports put fragments in either place
        let bag =
            [ ageText; levelText ]
            |> List.map (fun s -> s.Trim())
            |> String.concat " "
            |> fun s -> s.ToLowerInvariant()

        // Explicit adult buckets first
        if
            bag.Contains "over 30"
            || bag.Contains "> 30"
            || bag.Contains "o30"
            || bag.Contains "30+"
        then
            AgeGroup.Over30
        elif bag.Contains "adult" || bag.Contains "open" then
            // treat "Open" as Adult; if you prefer "Open" verbatim, change to AgeGroup.Other "Open"
            AgeGroup.Other "Adult"
        else
            // Youth (strip trailing B/G and tolerate U-10 / U 10)
            let m =
                Regex.Match(bag, @"\bu\s*-?\s*(\d{1,2})\s*([bg])?\b", RegexOptions.IgnoreCase)

            if m.Success then
                let u = m.Groups.[1].Value
                AgeGroup.Other("U" + u)
            else
                AgeGroup.Other ""

    type private Row =
        { GameNumber: string
          Date: string
          Time: string
          AgeText: string
          LevelText: string
          GenderText: string
          Location: string
          Resource: string
          SubResource: string
          Home: string
          Away: string
          Description: string }

    let private asRow (cols: string list) : Row option =
        match cols with
        | a :: b :: c :: d :: e :: f :: g :: h :: i :: j :: k :: l :: _ ->
            Some
                { GameNumber = a
                  Date = b
                  Time = c
                  AgeText = d
                  LevelText = e
                  GenderText = f
                  Location = g
                  Resource = h
                  SubResource = i
                  Home = j
                  Away = k
                  Description = l }
        | _ -> None

    /// Public: parse GameOfficials CSV → GameInput list
    /// Signature matches Ports.Importer: path -> myName (unused here) -> list
    let read (path: string) (_myName: string option) : GameInput list =
        let lines = File.ReadLines(path) |> Seq.toList

        if lines.IsEmpty then
            []
        else

            let mutable acc: GameInput list = []

            for line in lines do
                let cols = parseCsvLine line

                if not (isHeader cols) then
                    match asRow cols with
                    | None -> ()
                    | Some r ->
                        match tryParseDate r.Date, tryParseTime r.Time with
                        | Some d, Some t ->
                            let baseGame =
                                { Details =
                                    { ID = r.GameNumber
                                      Date = d.Date + t
                                      Venue = r.Location
                                      SubVenue = r.Resource
                                      Home = r.Home
                                      Away = r.Away
                                      Gender = genderOf r.GenderText r.LevelText
                                      Notes = "" }
                                  // GameOfficials doesn’t imply a split (always single instance)
                                  AgeSequence = [ ageGroupOf r.AgeText r.LevelText ] // keep type happy; no split downstream
                                  Officials = [] // no crew in this export
                                }

                            let notes = trimOrEmpty r.Description

                            let game =
                                if String.IsNullOrWhiteSpace notes then
                                    baseGame
                                else
                                    { baseGame with
                                        Details = { baseGame.Details with Notes = notes } }

                            acc <- acc @ [ game ]
                        | _ -> ()

            acc
