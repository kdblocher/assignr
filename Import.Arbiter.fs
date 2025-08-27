// Import.Arbiter.fs
namespace AssignrImport.Import

open System
open System.Globalization
open System.IO
open System.Text
open System.Text.RegularExpressions
open AssignrImport.Core
open AssignrImport.Util

module Arbiter =

    let private parseGameId (s: string) =
        let m = Regex.Match(s, @"^\s*(\d+)")

        if m.Success then
            m.Groups.[1].Value
        else
            failwithf "Invalid game ID %s" s

    let private tryParseDateTime (s: string) =
        if String.IsNullOrWhiteSpace s then
            None
        else
            let cleaned = Regex.Replace(s, @"\([^)]*\)", "").Trim()

            let fmts =
                [| "M/d/yyyy h:mm tt"
                   "M/d/yyyy hh:mm tt"
                   "M/d/yy h:mm tt"
                   "M/d/yy hh:mm tt" |]

            let mutable dt = Unchecked.defaultof<DateTime>

            if DateTime.TryParseExact(cleaned, fmts, CultureInfo("en-US"), DateTimeStyles.AllowWhiteSpaces, &dt) then
                Some dt
            elif DateTime.TryParse(cleaned, CultureInfo("en-US"), DateTimeStyles.AllowWhiteSpaces, &dt) then
                Some dt
            else
                None

    let private isHeaderCols (cols: string list) =
        match cols with
        | g :: dt :: sl :: site :: home :: away :: _ ->
            g.Equals("Game", StringComparison.OrdinalIgnoreCase)
            && dt.Equals("Date & Time", StringComparison.OrdinalIgnoreCase)
            && sl.Equals("Sport & Level", StringComparison.OrdinalIgnoreCase)
            && site.Equals("Site", StringComparison.OrdinalIgnoreCase)
            && home.Equals("Home", StringComparison.OrdinalIgnoreCase)
            && away.Equals("Away", StringComparison.OrdinalIgnoreCase)
        | _ -> false

    let private (|RoleToken|_|) (s: string) =
        if String.IsNullOrWhiteSpace s then
            None
        else
            let t = s.Trim()

            if
                t.Equals("Referee", StringComparison.OrdinalIgnoreCase)
                || t.Equals("R", StringComparison.OrdinalIgnoreCase)
            then
                Some Role.Referee
            elif
                t.Equals("AR", StringComparison.OrdinalIgnoreCase)
                || t.Equals("Assistant Referee", StringComparison.OrdinalIgnoreCase)
                || t.Equals("Asst. Referee", StringComparison.OrdinalIgnoreCase)
                || t.Equals("Asst Referee", StringComparison.OrdinalIgnoreCase)
            then
                Some Role.AssistantReferee
            else
                None

    // Parse "Sport & Level": return (Gender, AgeSequence list in source order)
    // Examples:
    //  - "Boys HS SoccerVarsity"        -> (Boys,   [Varsity])
    //  - "Girls HS SoccerJV"            -> (Girls,  [JV])
    //  - "Boys HS SoccerVarsity/JV"     -> (Boys,   [Varsity; JV])
    //  - "Girls HS SoccerJV/Varsity"    -> (Girls,  [JV; Varsity])
    let private parseSportLevel (sportLevel: string) : Gender * AgeGroup list =
        if String.IsNullOrWhiteSpace sportLevel then
            Gender.Unknown, [ AgeGroup.JV ]
        else
            // capture gender and remove leading "<Boys|Girls> HS Soccer"
            let m =
                Regex.Match(sportLevel, @"^\s*(Boys|Girls)\s+HS\s+Soccer\s*(.*)$", RegexOptions.IgnoreCase)

            let gender, rest =
                if m.Success then
                    let g =
                        if m.Groups.[1].Value.Equals("Boys", StringComparison.OrdinalIgnoreCase) then
                            Gender.Boys
                        else
                            Gender.Girls

                    g, m.Groups.[2].Value
                else
                    // fallback: try to infer gender; keep entire string as rest
                    Gender.ofText sportLevel, sportLevel

            // split levels by '/', map tokens
            let levels =
                rest.Split([| '/' |], StringSplitOptions.RemoveEmptyEntries)
                |> Array.map (fun s -> s.Trim())
                |> Array.choose (fun t ->
                    if t.StartsWith("Varsity", StringComparison.OrdinalIgnoreCase) then
                        Some AgeGroup.Varsity
                    elif
                        t.Equals("JV", StringComparison.OrdinalIgnoreCase)
                        || t.IndexOf("Junior Varsity", StringComparison.OrdinalIgnoreCase) >= 0
                    then
                        Some AgeGroup.JV
                    else
                        None)
                |> Array.toList

            let levels =
                match levels with
                | [] -> [ AgeGroup.JV ] // sensible default
                | xs -> xs

            gender, levels

    type private Pending =
        { ID: string
          Date: DateTime
          Venue: string
          Home: string
          Away: string
          Gender: Gender
          AgeSequence: AgeGroup list
          Notes: string
          Officials: (Role * string) list }

    let private toGameInput (p: Pending) : GameInput =
        { ID = p.ID
          Date = p.Date
          Venue = p.Venue
          SubVenue = ""
          Home = p.Home
          Away = p.Away
          AgeSequence = p.AgeSequence
          Notes = p.Notes
          Officials = p.Officials
          Gender = p.Gender }

    /// Public: parse Arbiter TXT into a list of GameInput (fully structured, no string hacks).
    /// Signature matches Ports.Importer: path -> myName (unused here) -> list
    // 3) In read(), simplify the start index and guard the row matching with the helpers

    let read (path: string) (_myName: string) : GameInput list =
        let lines = File.ReadLines(path) |> Seq.toList

        if lines.IsEmpty then
            []
        else

            let mutable acc: GameInput list = []
            let mutable cur: Pending option = None

            let flush () =
                match cur with
                | Some p ->
                    acc <- acc @ [ toGameInput p ]
                    cur <- None
                | None -> ()

            let rec loop i =
                if i >= lines.Length then
                    flush ()
                else
                    let cols = parseCsvLine lines.[i]

                    // Skip header rows anywhere in the file
                    if isHeaderCols cols then
                        loop (i + 1)
                    else
                        match cols with
                        // Game row: only if Date & Time parses
                        | gameIdRaw :: dateTimeStr :: sportLevel :: site :: home :: away :: _ ->
                            match tryParseDateTime dateTimeStr with
                            | Some dt ->
                                flush ()
                                let gender, ages = parseSportLevel sportLevel

                                cur <-
                                    Some
                                        { ID = parseGameId gameIdRaw

                                          Date = dt
                                          Venue = site
                                          Home = home
                                          Away = away
                                          Gender = gender
                                          AgeSequence = ages
                                          Notes = ""
                                          Officials = [] }

                                loop (i + 1)
                            | None ->
                                // Not a valid game line (e.g., "Date & Time"), keep scanning
                                match cols with
                                | RoleToken role :: name :: _ ->
                                    match cur with
                                    | Some p ->
                                        cur <-
                                            Some
                                                { p with
                                                    Officials = p.Officials @ [ (role, name) ] }

                                        loop (i + 1)
                                    | None ->
                                        // orphan official line; skip
                                        loop (i + 1)
                                | _ -> loop (i + 1)

                        // Fallback official row (in case there are lines that start directly with role)
                        | RoleToken role :: name :: _ ->
                            match cur with
                            | Some p ->
                                cur <-
                                    Some
                                        { p with
                                            Officials = p.Officials @ [ (role, name) ] }

                                loop (i + 1)
                            | None -> loop (i + 1)

                        // Anything else: skip
                        | _ -> loop (i + 1)

            loop 0
            acc
