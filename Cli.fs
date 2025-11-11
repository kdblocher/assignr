namespace AssignrImport

open System
open AssignrImport.Ports

module Cli =

    type CliArgs =
        { siteId: string
          league: string
          venue: string option
          tzId: string
          dryRun: bool
          assignments: AssignMode
          includeUnassigned: bool
          dedup: bool
          canonicalizeVenues: bool
          myName: string option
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

    let private parseStrOpt (opt: string) =
        Array.tryFind (fun (arg: string) -> arg.StartsWith("--" + opt + "="))
        >> Option.bind (fun a -> a.Substring(opt.Length + 3) |> norm)

    let private parseOpt parser dv opt =
        parseStrOpt opt >> Option.map parser >> Option.defaultValue dv

    let private parseBoolOpt = parseOpt (fun v -> v.ToLowerInvariant() = "true") true

    let parseWithEnv (getEnv: string -> string option) (argv: string array) : CliArgs =
        let parseStrOpt arg = parseStrOpt arg argv
        let parseBoolOpt arg = parseBoolOpt arg argv

        let parseBoolOptWithDefault dv arg =
            parseOpt (fun v -> v.ToLowerInvariant() = "true") dv arg argv

        let parseOpt parser dv arg = parseOpt parser dv arg argv

        let req arg =
            match parseStrOpt arg with
            | Some v -> v
            | None -> failwithf "Missing --%s" arg

        let envOr name envVar =
            parseStrOpt name
            |> Option.defaultWith (fun () ->
                getEnv envVar
                |> Option.bind norm
                |> Option.defaultWith (fun () -> failwithf "Missing --%s or %s" name envVar))

        let assignments = parseOpt parseAssignMode AssignMode.AssignNone "assignments"

        let myName =
            (match assignments with
             | AssignMode.AssignMe -> req >> Some
             | _ -> parseStrOpt)
                "my-name"

        { siteId = req "site-id"
          league = req "league"
          venue = parseStrOpt "venue"
          tzId = parseStrOpt "tz" |> Option.defaultValue "America/Chicago"
          dryRun = parseBoolOpt "dry-run"
          assignments = assignments
          includeUnassigned = parseBoolOpt "include-unassigned"
          dedup = parseBoolOpt "dedup"
          canonicalizeVenues = parseBoolOptWithDefault false "canonicalize-venues"
          myName = myName
          clientId = envOr "client-id" "ASSIGNR_CLIENT_ID"
          clientSecret = envOr "client-secret" "ASSIGNR_CLIENT_SECRET"
          importPath = req "import"
          importKind = req "import-kind" |> parseImportKind
          exportKind = req "export-kind" |> parseExportKind
          csvOutput = parseStrOpt "csv-output" }

    let parse = parseWithEnv (System.Environment.GetEnvironmentVariable >> Option.ofObj)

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
            "siteId=%s leagueName=%s tzId=%s dryRun=%b assignments=%A includeUnassigned=%b dedup=%b canonicalizeVenues=%b myName=%s importKind=%A importPath=%s exportKind=%A csvOutput=%s clientId=%s clientSecret=%s"
            c.siteId
            c.league
            c.tzId
            c.dryRun
            c.assignments
            c.includeUnassigned
            c.dedup
            c.canonicalizeVenues
            (defaultArg c.myName "(none)")
            c.importKind
            c.importPath
            c.exportKind
            (defaultArg c.csvOutput "(none)")
            (mask c.clientId)
            (mask c.clientSecret)
