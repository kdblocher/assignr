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

    let parse (argv: string[]) : CliArgs =
        let lookOpt (k: string) =
            argv
            |> Array.tryFind (fun a -> a.StartsWith(k + "="))
            |> Option.bind (fun a ->
                let v = a.Substring(k.Length + 1)
                if String.IsNullOrWhiteSpace v then None else Some(v.Trim()))

        let req name =
            match lookOpt ("--" + name) with
            | Some v -> v
            | None -> failwithf "Missing --%s" name

        let envOr name envVar =
            match lookOpt ("--" + name) with
            | Some v -> v.Trim()
            | None ->
                let v = System.Environment.GetEnvironmentVariable envVar

                if String.IsNullOrWhiteSpace v then
                    failwithf "Missing --%s or %s" name envVar

                v.Trim()

        { siteId = req "site-id"
          leagueName = req "league-name"
          tzId = lookOpt "--tz" |> Option.defaultValue "America/Chicago"
          dryRun =
            lookOpt "--dry-run"
            |> Option.map (fun v -> v.ToLowerInvariant() = "true")
            |> Option.defaultValue true
          assignments =
            lookOpt "--assignments"
            |> Option.map parseAssignMode
            |> Option.defaultValue AssignMode.AssignNone
          includeUnassigned =
            lookOpt "--include-unassigned"
            |> Option.map (fun v -> v.ToLowerInvariant() = "true")
            |> Option.defaultValue true
          myName = req "my-name"
          clientId = envOr "client-id" "ASSIGNR_CLIENT_ID"
          clientSecret = envOr "client-secret" "ASSIGNR_CLIENT_SECRET"
          importPath = req "import"
          importKind = req "import-kind" |> parseImportKind
          exportKind = req "export-kind" |> parseExportKind
          csvOutput = lookOpt "--csv-output" }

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
            "siteId=%s leagueName=%s tzId=%s dryRun=%b assignments=%A myName=%s importKind=%A importPath=%s exportKind=%A csvOutput=%s clientId=%s clientSecret=%s"
            c.siteId
            c.leagueName
            c.tzId
            c.dryRun
            c.assignments
            c.myName
            c.importKind
            c.importPath
            c.exportKind
            (defaultArg c.csvOutput "(none)")
            (mask c.clientId)
            (mask c.clientSecret)
