// Import.GotSport.fs
namespace AssignrImport.Import

open System
open System.Globalization
open System.IO
open System.Text
open System.Collections.Generic
open AssignrImport.Core

module GotSport =

    // --- tiny CSV (quotes, "" escapes) ---
    let private splitCsv (line: string) =
        let acc, sb = ResizeArray<string>(), StringBuilder()
        let mutable i, inQ = 0, false

        let inline flush () =
            acc.Add(sb.ToString())
            sb.Clear() |> ignore

        while i < line.Length do
            let c = line.[i]

            if inQ then
                if c = '"' then
                    if i + 1 < line.Length && line.[i + 1] = '"' then
                        sb.Append('"') |> ignore
                        i <- i + 1
                    else
                        inQ <- false
                else
                    sb.Append(c) |> ignore
            else
                match c with
                | '"' -> inQ <- true
                | ',' -> flush ()
                | _ -> sb.Append(c) |> ignore

            i <- i + 1

        flush ()
        acc |> Seq.map (fun s -> s.Trim()) |> Seq.toArray

    // ---------- header + value helpers ----------

    let private norm (s: string) =
        if isNull s then "" else s.Trim().ToLowerInvariant()

    /// Build a header index with case-insensitive lookup and alias support
    let private headerIndex (headers: string[]) =
        let dict = Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)

        headers
        |> Array.iteri (fun i h ->
            if not (String.IsNullOrWhiteSpace h) then
                dict[norm h] <- i)

        dict

    let private tryGet (hdr: Dictionary<string, int>) (aliases: string list) (row: string[]) =
        aliases
        |> List.tryPick (fun a ->
            match hdr.TryGetValue(norm a) with
            | true, idx when idx < row.Length ->
                let v = row[idx].Trim()
                if v = "" then None else Some v
            | _ -> None)

    let private parseDate (s: string) =
        // e.g. "9/9/2025", "09/09/2025"
        let fmts = [| "M/d/yyyy"; "MM/dd/yyyy" |]
        let mutable dt = Unchecked.defaultof<DateTime>

        if DateTime.TryParseExact(s, fmts, CultureInfo("en-US"), DateTimeStyles.None, &dt) then
            Some dt
        else
            None

    let private parseTime (s: string) =
        // Accept "4:30 PM", "16:30", "4:30PM"
        let fmts = [| "h:mm tt"; "hh:mm tt"; "h:mmtt"; "hh:mmtt"; "H:mm" |]
        let mutable tm = Unchecked.defaultof<DateTime>

        if DateTime.TryParseExact(s, fmts, CultureInfo("en-US"), DateTimeStyles.NoCurrentDateDefault, &tm) then
            Some tm.TimeOfDay
        else
            None

    let private genderOf (s: string option) : Gender =
        match s with
        | None -> Gender.Unknown
        | Some v ->
            let t = norm v

            if t.StartsWith("boys") || t.StartsWith("men") || t = "m" then
                Gender.Boys
            elif t.StartsWith("girls") || t.StartsWith("women") || t = "f" then
                Gender.Girls
            elif t.Contains("coed") || t.Contains("co-ed") || t.Contains("mixed") || t = "co" then
                Gender.Coed
            else
                Gender.Unknown

    let private ageGroupOf (division: string) : AgeGroup =
        match (norm division) with
        | d when d.Contains("varsity") -> AgeGroup.Varsity
        | d when d = "jv" || d.Contains("junior varsity") -> AgeGroup.JV
        | d when d.StartsWith("u") ->
            // e.g., "U14 Boys" -> Other "U14"
            let u =
                d |> Seq.takeWhile (fun ch -> Char.IsLetterOrDigit ch) |> Seq.toArray |> String

            let og = AgeGroup.Other u
            og
        | d when
            d.Contains("over 30")
            || d.Contains("030")
            || d.Contains("o30")
            || d.Contains("over30")
            ->
            AgeGroup.Over30
        | d -> AgeGroup.Other d

    /// Public: parse GotSport CSV into GameInput list
    let read (path: string) (_myName: string) : GameInput list =
        let lines = File.ReadLines(path) |> Seq.toArray

        if lines.Length = 0 then
            []
        else

            let headers = splitCsv lines.[0]
            let hdr = headerIndex headers

            // Common header aliases seen from GotSport exports
            let idCols = [ "Game Number"; "Game #"; "Game ID"; "Match #"; "Match ID" ]
            let dateCols = [ "Game Date"; "Date" ]
            let timeCols = [ "Game Time"; "Time" ]
            let locCols = [ "Location"; "Complex"; "Site" ]
            let fieldCols = [ "Field"; "Sub-Location"; "Sub Field"; "Subresource" ]
            let homeCols = [ "Home Team"; "Home" ]
            let awayCols = [ "Away Team"; "Away" ]
            let divCols = [ "Division"; "Age Group"; "Bracket" ]
            let genderCols = [ "Gender" ]
            let noteCols = [ "Notes"; "Comments"; "Description" ]

            [ for i in 1 .. lines.Length - 1 do
                  if not (String.IsNullOrWhiteSpace lines.[i]) then
                      let row = splitCsv lines.[i]
                      let gid = tryGet hdr idCols row
                      let gdate = tryGet hdr dateCols row |> Option.bind parseDate
                      let gtime = tryGet hdr timeCols row |> Option.bind parseTime

                      match gid, gdate, gtime with
                      | Some id, Some d, Some t ->
                          let date = d.Date + t
                          let home = tryGet hdr homeCols row |> Option.defaultValue ""
                          let away = tryGet hdr awayCols row |> Option.defaultValue ""
                          let gender = genderOf (tryGet hdr genderCols row)

                          let ageGroup =
                              (tryGet hdr divCols row)
                              |> Option.map ageGroupOf
                              |> Option.defaultValue (AgeGroup.Other "")

                          let notes =
                              [ tryGet hdr noteCols row |> Option.defaultValue "" ]
                              |> List.filter (fun s -> not (String.IsNullOrWhiteSpace s))
                              |> String.concat " | "

                          yield
                              { Details =
                                  { ID = id
                                    Date = d.Date + t
                                    Venue = tryGet hdr locCols row |> Option.defaultValue ""
                                    SubVenue = tryGet hdr fieldCols row |> Option.defaultValue ""
                                    Home = home
                                    Away = away
                                    Gender = gender
                                    Notes = notes }
                                AgeSequence = [ ageGroup ]
                                Officials = [] // GotSport export typically doesn't include crew in this CSV
                              }
                      | _ -> () ]
