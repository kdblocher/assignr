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
              "Pattern" ]

    let private overrideVenue rowVenue venue =
        if rowVenue = venue then
            venue
        else
            Log.warn "Overriding venue %s with --venue option %s" rowVenue venue
            venue


    // Build one row as a dictionary<string,string>, based on a PlannedExport item
    let private buildRow
        (leagueName: string)
        (venueOpt: string option)
        (p: PlannedExport)
        : Dictionary<string, string> =
        let inst = p.Instance
        let details = inst.Details

        let toDateTimeStr (date: DateTime) format =
            date.ToString(format, Globalization.CultureInfo("en-US"))

        let a1, a2, a3 = Pattern.toCsvTriplet inst.Pattern

        let row = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        row.["Game ID"] <- details.ID
        row.["Date"] <- toDateTimeStr details.Date "MMM d yyyy"
        row.["Time"] <- toDateTimeStr details.Date "h:mm tt"

        row.["Venue"] <-
            venueOpt
            |> Option.map (overrideVenue details.Venue)
            |> Option.defaultValue details.Venue

        row.["Sub-Venue"] <- details.SubVenue
        row.["Age Group"] <- AgeGroup.toString inst.AgeGroup
        row.["Gender"] <- Gender.toString details.Gender
        row.["Home Team"] <- details.Home
        row.["Away Team"] <- details.Away
        row.["League"] <- leagueName
        row.["Pattern"] <- Pattern.toAssignrName inst.Pattern
        row.["Notes"] <- details.Notes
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
                        if cli.dedup then
                            match p.Existing with
                            | Some ex ->
                                Log.info
                                    "CSV: SKIP duplicate id=%s home='%s' away='%s' %s"
                                    ex.Id
                                    ex.Home
                                    ex.Away
                                    (ex.Date.ToString("yyyy-MM-dd HH:mm"))

                                None
                            | None -> Some(buildRow cli.league cli.venue p)
                        else
                            Some(buildRow cli.league cli.venue p))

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
