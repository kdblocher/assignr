namespace AssignrImport

open System
open AssignrImport.Ports

module Cli =

    type CliArgs =
        { siteId: string
          leagueName: string
          tzId: string
          dryRun: bool
          assignments: AssignMode
          includeUnassigned: bool
          myName: string
          clientId: string
          clientSecret: string
          importKind: ImportKind
          importPath: string
          exportKind: ExportKind
          csvOutput: string option }

    let private parseAssignMode (s: string) =
        match s.Trim().ToLowerInvariant() with
        | "none" -> AssignMode.AssignNone
        | "me" -> AssignMode.AssignMe
        | "all" -> AssignMode.AssignAll
        | x -> failwithf "Unknown --assignments=%s (use none|me|all)" x

    let private parseImportKind (s: string) =
        match s.Trim().ToLowerInvariant() with
        | "arbiter" -> ImportKind.Arbiter
        | "gameofficials" -> ImportKind.GameOfficials
        | "gotsport" -> ImportKind.GotSport
        | x -> failwithf "Unknown --import-kind '%s'" x

    let private parseExportKind (s: string) =
        match s.Trim().ToLowerInvariant() with
        | "assignr-api" -> ExportKind.AssignrApiExport
        | "assignr-csv" -> ExportKind.AssignrCsvExport
        | x -> failwithf "Unknown --export-kind=%s (use assignr-api|assignr-csv)" x

    let norm v =
        if String.IsNullOrWhiteSpace v then None else Some(v.Trim())

    let parse (argv: string array) : CliArgs =
        let parseOpt (s: string) =
            argv
            |> Array.tryFind (fun a -> a.StartsWith("--" + s + "="))
            |> Option.bind (fun a -> a.Substring(s.Length + 3) |> norm)

        let req s =
            match parseOpt s with
            | Some v -> v
            | None -> failwithf "Missing --%s" s

        let envOr name envVar =
            parseOpt name
            |> Option.defaultWith (fun () ->
                let v = System.Environment.GetEnvironmentVariable envVar

                norm v
                |> Option.defaultWith (fun () -> failwithf "Missing --%s or %s" name envVar))

        { siteId = req "site-id"
          leagueName = req "league-name"
          tzId = parseOpt "--tz" |> Option.defaultValue "America/Chicago"
          dryRun =
            parseOpt "dry-run"
            |> Option.map (fun v -> v.ToLowerInvariant() = "true")
            |> Option.defaultValue true
          assignments =
            parseOpt "assignments"
            |> Option.map parseAssignMode
            |> Option.defaultValue AssignMode.AssignNone
          includeUnassigned =
            parseOpt "include-unassigned"
            |> Option.map (fun v -> v.ToLowerInvariant() = "true")
            |> Option.defaultValue true
          myName = req "my-name"
          clientId = envOr "client-id" "ASSIGNR_CLIENT_ID"
          clientSecret = envOr "client-secret" "ASSIGNR_CLIENT_SECRET"
          importPath = req "import"
          importKind = req "import-kind" |> parseImportKind
          exportKind = req "export-kind" |> parseExportKind
          csvOutput = parseOpt "csv-output" }

    // ---- pretty CLI logging (with secrets masked) ----
    let private mask (s: string) =
        if String.IsNullOrWhiteSpace s then
            "(empty)"
        else
            let len = s.Length

            if len <= 4 then
                String.replicate len "*"
            else
                s.Substring(0, 2) + String.replicate (len - 4) "*" + s.Substring(len - 2)

    let toLogString (c: CliArgs) =
        sprintf
            "siteId=%s leagueName=%s tzId=%s dryRun=%b assignments=%A includeUnassigned=%s myName=%s importKind=%A importPath=%s exportKind=%A csvOutput=%s clientId=%s clientSecret=%s"
            c.siteId
            c.leagueName
            c.tzId
            c.dryRun
            c.assignments
            (c.includeUnassigned.ToString())
            c.myName
            c.importKind
            c.importPath
            c.exportKind
            (defaultArg c.csvOutput "(none)")
            (mask c.clientId)
            (mask c.clientSecret)
