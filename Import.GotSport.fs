// Import.GotSport.fs
namespace AssignrImport.Import

open System
open System.Globalization
open System.IO
open System.Text
open System.Collections.Generic
open AssignrImport.Core
open System.Text.RegularExpressions

module GotSport =

    // --- tiny CSV (quotes, "" escapes) -> string[] ---
    let private splitCsv (line: string) =
        let acc = ResizeArray<string>()
        let sb = StringBuilder()
        let mutable i = 0
        let mutable inQ = false

        let flush () =
            acc.Add(sb.ToString().Trim())
            sb.Clear() |> ignore

        while i < (if isNull line then 0 else line.Length) do
            let c = line.[i]

            if inQ then
                if c = '"' then
                    // escaped quote?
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
        acc.ToArray()

    // normalize a header key
    let private norm (s: string) =
        if isNull s then "" else s.Trim().ToLowerInvariant()

    // Build header index: normalized header -> column index
    let private headerIndex (headers: string[]) =
        let dict = Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)

        headers
        |> Array.iteri (fun i h ->
            let k = norm h

            if not (String.IsNullOrWhiteSpace k) && not (dict.ContainsKey k) then
                dict[k] <- i)

        dict

    // Try get a field by any of the given aliases (list) from a row (array)
    let private tryGet (hdr: Dictionary<string, int>) (aliases: string list) (row: string[]) =
        aliases
        |> List.tryPick (fun a ->
            match hdr.TryGetValue(norm a) with
            | true, idx when idx < row.Length -> Some row.[idx]
            | _ -> None)

    // --- parsing helpers ---
    let private parseDate (s: string) =
        if String.IsNullOrWhiteSpace s then
            None
        else
            let fmts = [| "M/d/yyyy"; "MM/dd/yyyy"; "M/d/yy"; "MM/dd/yy" |]
            let mutable d = Unchecked.defaultof<DateTime>

            if DateTime.TryParseExact(s.Trim(), fmts, CultureInfo("en-US"), DateTimeStyles.None, &d) then
                Some d.Date
            else if DateTime.TryParse(s.Trim(), CultureInfo("en-US"), DateTimeStyles.None, &d) then
                Some d.Date
            else
                None

    let private parseTime (s: string) =
        if String.IsNullOrWhiteSpace s then
            None
        else
            let fmts = [| "h:mmtt"; "hh:mmtt"; "h:mm tt"; "hh:mm tt"; "H:mm"; "HH:mm" |]
            let mutable tm = Unchecked.defaultof<DateTime>

            if
                DateTime.TryParseExact(s.Trim(), fmts, CultureInfo("en-US"), DateTimeStyles.NoCurrentDateDefault, &tm)
            then
                Some tm.TimeOfDay
            else
                match TimeSpan.TryParse(s.Trim()) with
                | true, ts -> Some ts
                | _ -> None

    let private normalizeSubVenue (s: string) =
        if isNull s then
            ""
        else
            let s = s.Trim()
            // If there’s a digit, keep from the first digit to the end; else return original
            let m = Regex.Match(s, @"\d+.*$")
            if m.Success then m.Value.Trim() else s

    let private genderOf (s: string option) : Gender =
        match s with
        | None -> Gender.Unknown
        | Some v ->
            let t = v.Trim().ToLowerInvariant()

            if t.StartsWith("boys") || t.StartsWith("men") || t = "b" || t = "m" || t = "male" then
                Gender.Boys
            elif
                t.StartsWith("girls")
                || t.StartsWith("women")
                || t = "g"
                || t = "f"
                || t = "female"
            then
                Gender.Girls
            elif t.Contains("coed") then
                Gender.Coed
            else
                Gender.Unknown

    let private ageGroupOf (division: string) : AgeGroup =
        let dRaw = if isNull division then "" else division.Trim()
        let d = dRaw.ToLowerInvariant()

        if d.Contains("varsity") && not (d.Contains("junior")) then
            AgeGroup.Varsity
        elif d = "jv" || d.Contains("junior varsity") then
            AgeGroup.JV
        elif
            d.Contains("over 30")
            || d.Contains("o30")
            || d.Contains("over30")
            || d.Contains("030")
        then
            AgeGroup.Over30
        else
            // Match Uxx, U-xx, U xx, optionally followed by a single B/G that we ignore
            // Examples matched: "U10", "U-10", "U 10", "U10B", "U10G", "U10 Boys", "U10 Girls"
            let m = Regex.Match(dRaw, @"^\s*[Uu]\s*-?\s*(\d{1,2})([BbGg])?")

            if m.Success then
                let age = m.Groups.[1].Value
                AgeGroup.Other("U" + age)
            else
                AgeGroup.Other("")

    /// Public: parse GotSport-like CSV → GameInput list
    /// Recognizes columns commonly seen in tournament exports (ID/Match #, Date, Start Time, Venue, Field, Teams, Division/Age, Gender, Status/Host/Description, Officials...)
    let read (path: string) (_myName: string option) : GameInput list =
        let lines = File.ReadLines(path) |> Seq.toArray

        if lines.Length = 0 then
            []
        else
            let headers = splitCsv lines.[0]
            let hdr = headerIndex headers

            // Common header aliases (your uploaded file included many of these)
            let idCols = [ "Game Number"; "Game #"; "Match #"; "Match Number" ]

            let dateCols = [ "Date"; "Game Date" ]
            let timeCols = [ "Start Time"; "Game Time"; "Time"; "Kickoff" ]
            let locCols = [ "Venue"; "Location"; "Complex"; "Site" ]

            let fieldCols =
                [ "Field"; "Field Number"; "Sub-Location"; "Sub Field"; "Subresource" ]

            let homeCols = [ "Home Team"; "Home" ]
            let awayCols = [ "Away Team"; "Away" ]
            let divCols = [ "Division"; "Age"; "Age Group"; "Bracket" ]
            let genderCols = [ "Gender" ]
            let noteCols = [ "Notes"; "Comments"; "Description"; "Status"; "Host" ]

            // Optional officials
            let refCols = [ "Referee"; "Center"; "CR" ]
            let ar1Cols = [ "Asst Referee 1"; "Assistant Referee 1"; "AR1"; "AR 1" ]
            let ar2Cols = [ "Asst Referee 2"; "Assistant Referee 2"; "AR2"; "AR 2" ]
            let fourthCols = [ "4th Official"; "Fourth Official"; "4th" ]

            [ for i in 1 .. lines.Length - 1 do
                  if not (String.IsNullOrWhiteSpace lines.[i]) then
                      let row: string[] = splitCsv lines.[i]
                      let gid = tryGet hdr idCols row
                      let gdate = tryGet hdr dateCols row |> Option.bind parseDate
                      let gtime = tryGet hdr timeCols row |> Option.bind parseTime

                      match gdate, gtime with
                      | Some d, Some t ->
                          let date = d.Date + t
                          let home = tryGet hdr homeCols row |> Option.defaultValue ""
                          let away = tryGet hdr awayCols row |> Option.defaultValue ""
                          let gender = genderOf (tryGet hdr genderCols row)

                          let ageGroup =
                              (tryGet hdr divCols row)
                              |> Option.map ageGroupOf
                              |> Option.defaultValue (AgeGroup.Other "")

                          let venue = tryGet hdr locCols row |> Option.defaultValue ""

                          let field =
                              tryGet hdr fieldCols row
                              |> Option.map normalizeSubVenue
                              |> Option.defaultValue ""

                          let notes =
                              [ tryGet hdr noteCols row |> Option.defaultValue "" ]
                              |> List.filter (fun s -> not (String.IsNullOrWhiteSpace s))
                              |> String.concat " | "

                          yield
                              { Details =
                                  { ID = defaultArg gid "" // allow missing
                                    Date = date
                                    Venue = venue
                                    SubVenue = field
                                    Home = home
                                    Away = away
                                    Gender = gender
                                    Notes = notes }
                                AgeSequence = [ ageGroup ]
                                Officials =
                                  [ // optional crew if present
                                    match tryGet hdr refCols row with
                                    | Some name when not (String.IsNullOrWhiteSpace name) -> yield (Role.Referee, name)
                                    | _ -> ()
                                    match tryGet hdr ar1Cols row with
                                    | Some name when not (String.IsNullOrWhiteSpace name) ->
                                        yield (Role.AssistantReferee, name)
                                    | _ -> ()
                                    match tryGet hdr ar2Cols row with
                                    | Some name when not (String.IsNullOrWhiteSpace name) ->
                                        yield (Role.AssistantReferee, name)
                                    | _ -> ()
                                    match tryGet hdr fourthCols row with
                                    | Some name when not (String.IsNullOrWhiteSpace name) ->
                                        // map 4th into AssistantReferee role
                                        yield (Role.AssistantReferee, name)
                                    | _ -> () ] }
                      | _ -> () ]
