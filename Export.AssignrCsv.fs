namespace AssignrImport.Export

open System
open System.IO
open System.Collections.Generic
open System.Text.RegularExpressions // <— ADD
open AssignrImport
open AssignrImport.Cli
open AssignrImport.Core
open AssignrImport.Ports

module AssignrCsv =

    let private escape (s: string) =
        if isNull s then
            ""
        else
            let needQuote = s.Contains(",") || s.Contains("\"") || s.Contains("\n")
            let t = s.Replace("\"", "\"\"")
            if needQuote then "\"" + t + "\"" else t

    // Full header order
    let private headers: string list =
        [ "Game ID"
          "Date"
          "Time"
          "Venue"
          "Sub-Venue"
          "Age Group"
          "Gender"
          "Home Team"
          "Away Team"
          "League"
          "Game Type"
          "Pattern"
          "Paid By"
          "Assignor Name"
          "Notes"
          "Assignor Notes"
          "Assigned Official 1"
          "Assigned Official 2"
          "Assigned Official 3" ]

    // Columns we ALWAYS keep, even if empty
    let private requiredHeaders: Set<string> =
        set
            [ "Date"
              "Time"
              "Venue"
              "Age Group"
              "Home Team"
              "Away Team"
              "League"
              "Pattern"
              "Assigned Official 1"
              "Assigned Official 2"
              "Assigned Official 3" ]

    // --- NEW: gender inference from text -------------------------------------------------
    // Heuristics:
    //   - tokens: girls/girl/women/lady/ladies/female -> "Girls"
    //   - tokens: boys/boy/men/male/gents -> "Boys"
    //   - youth shorthand: U## G -> Girls, U## B -> Boys
    //   - standalone G / B tokens (careful, word-bounded)
    // If both hit (ambiguous), leave empty.
    let private rxGirls =
        Regex(
            @"(?ix)
            \b(girls?|women|lad(?:y|ies)|female)\b
            | \bU\d{1,2}\s*G\b
            | (?<=\bU\d{1,2}\s)G\b
            | \bG\b
        ",
            RegexOptions.Compiled
        )

    let private rxBoys =
        Regex(
            @"(?ix)
            \b(boys?|men|male|gents?)\b
            | \bU\d{1,2}\s*B\b
            | (?<=\bU\d{1,2}\s)B\b
            | \bB\b
        ",
            RegexOptions.Compiled
        )

    let private inferGenderFrom (texts: string list) =
        let texts =
            texts
            |> List.choose (fun s -> if String.IsNullOrWhiteSpace s then None else Some s)

        let hasGirls = texts |> List.exists rxGirls.IsMatch
        let hasBoys = texts |> List.exists rxBoys.IsMatch

        match hasGirls, hasBoys with
        | true, false -> "Girls"
        | false, true -> "Boys"
        | _ -> "" // ambiguous or unknown -> empty so the column can be dropped if unused

    // Build one row as a dictionary<string,string>, based on a PlannedExport item
    let private buildRow (cli: CliArgs) (p: PlannedExport) : Dictionary<string, string> =
        let inst = p.Instance

        let dateStr =
            inst.StartLocal.ToString("MMM d yyyy", Globalization.CultureInfo("en-US"))

        let timeStr =
            inst.StartLocal.ToString("h:mm tt", Globalization.CultureInfo("en-US"))

        let age = AgeGroup.toAssignrName inst.AgeGroup

        // Assigned officials: Ref in slot 1, ARs in slots 2/3
        let refs =
            p.Assigned
            |> List.choose (fun (r, n) ->
                match r with
                | Role.Referee -> Some n
                | _ -> None)

        let ars =
            p.Assigned
            |> List.choose (fun (r, n) ->
                match r with
                | Role.AssistantReferee -> Some n
                | _ -> None)

        let a1 = refs |> List.tryHead |> Option.defaultValue ""
        let a2 = ars |> List.tryHead |> Option.defaultValue ""

        let a3 =
            match ars with
            | _ :: second :: _ -> second
            | _ -> ""

        // --- NEW: infer gender from names/notes
        let gender = inferGenderFrom [ inst.Home; inst.Away; inst.Notes ]

        let row = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        row.["Game ID"] <- inst.ID |> Option.defaultValue ""
        row.["Date"] <- dateStr
        row.["Time"] <- timeStr
        row.["Venue"] <- inst.Venue
        row.["Sub-Venue"] <- ""
        row.["Age Group"] <- age
        row.["Gender"] <- gender // <— now inferred
        row.["Home Team"] <- inst.Home
        row.["Away Team"] <- inst.Away
        row.["League"] <- cli.leagueName
        row.["Game Type"] <- ""
        row.["Pattern"] <- "Diagonal (3)"
        row.["Paid By"] <- ""
        row.["Assignor Name"] <- ""
        row.["Notes"] <- inst.Notes
        row.["Assignor Notes"] <- ""
        row.["Assigned Official 1"] <- a1
        row.["Assigned Official 2"] <- a2
        row.["Assigned Official 3"] <- a3
        row

    let mkCsvExporter (cli: Cli.CliArgs) : Ports.Exporter =
        { Execute =
            fun planned ->
                let outPath =
                    match cli.csvOutput with
                    | Some p -> p
                    | None ->
                        let p = Path.Combine(Directory.GetCurrentDirectory(), "assignr-upload.csv")
                        Log.warn "--csv-output not provided; defaulting to %s" p
                        p

                // Pass 1: build all rows (skip dupes)
                let rows =
                    planned
                    |> List.choose (fun p ->
                        match p.Existing with
                        | Some ex ->
                            Log.info
                                "CSV: SKIP duplicate existingId=%d home='%s' away='%s' %s"
                                ex.Id
                                ex.HomeTeam
                                ex.AwayTeam
                                (ex.StartsAt.ToString("yyyy-MM-dd HH:mm"))

                            None
                        | None -> Some(buildRow cli p))

                if rows.IsEmpty then
                    use sw = new StreamWriter(outPath, false, System.Text.Encoding.UTF8)
                    let keep = headers |> List.filter (fun h -> requiredHeaders.Contains h)
                    sw.WriteLine(String.Join(",", keep |> List.map escape))
                    Log.info "Wrote CSV: %s (new=0, skipped dupes=%d)" outPath (planned.Length)
                else
                    // Determine which headers have values in any row
                    let nonEmptyHeaders =
                        rows
                        |> List.fold
                            (fun acc row ->
                                headers
                                |> List.fold
                                    (fun st h ->
                                        let v = if row.ContainsKey h then row.[h] else ""
                                        if String.IsNullOrWhiteSpace v then st else Set.add h st)
                                    acc)
                            Set.empty

                    // Required ∪ Non-empty
                    let keepHeaders =
                        headers
                        |> List.filter (fun h -> requiredHeaders.Contains h || nonEmptyHeaders.Contains h)

                    let omitted = headers |> List.except keepHeaders

                    if omitted.Length > 0 then
                        Log.info "CSV: omitting empty columns: %s" (String.Join(", ", omitted))

                    use sw = new StreamWriter(outPath, false, System.Text.Encoding.UTF8)
                    sw.WriteLine(String.Join(",", keepHeaders |> List.map escape))

                    for row in rows do
                        let cells =
                            keepHeaders
                            |> List.map (fun h -> if row.ContainsKey h then escape row.[h] else "")

                        sw.WriteLine(String.Join(",", cells))

                    Log.info
                        "Wrote CSV: %s (new=%d, skipped dupes=%d)"
                        outPath
                        rows.Length
                        (planned.Length - rows.Length) }
