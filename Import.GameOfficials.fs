// Import.GameOfficials.fs
namespace AssignrImport.Import

open System
open System.Globalization
open System.IO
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

    let private joinVenue (location: string) (resource: string) (subres: string) =
        let parts =
            [ location
              if not (String.IsNullOrWhiteSpace resource) then
                  resource
              if not (String.IsNullOrWhiteSpace subres) && subres <> "-" && subres <> " " then
                  subres ]
            |> List.choose (fun s -> if String.IsNullOrWhiteSpace s then None else Some(s.Trim()))

        String.Join(", ", parts)

    let private genderOf (s: string) : Gender =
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
                Gender.Unknown // "coed" etc. → Unknown for now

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
    let read (path: string) (_myName: string) : GameInput list =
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
                            acc <-
                                acc
                                @ [ { Details =
                                        { ID = r.GameNumber
                                          Date = d.Date + t
                                          Venue = r.Location
                                          SubVenue = r.Resource
                                          Home = r.Home
                                          Away = r.Away
                                          Gender = genderOf r.GenderText
                                          Notes = "" }
                                      // GameOfficials doesn’t imply a split (always single instance)
                                      AgeSequence = [ AgeGroup.Over30 ] // keep type happy; no split downstream
                                      Officials = [] // no crew in this export
                                    } ]
                        | _ -> ()

            acc
