namespace AssignrImport

open System
open AssignrImport.Ports

module Cli =

    type MissingValueRequest =
        { Arg: string
          ConfigKey: string option
          EnvVar: string option
          DefaultValue: string option }

    type MissingValueResolver = MissingValueRequest -> string option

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

    let private parseBoolString (value: string) =
        match value.Trim().ToLowerInvariant() with
        | "true"
        | "1"
        | "yes"
        | "y" -> true
        | "false"
        | "0"
        | "no"
        | "n" -> false
        | _ -> failwithf "Invalid boolean value '%s' (use true/false)" value

    let private parseCore
        (getConfig: string -> string option)
        (getEnv: string -> string option)
        (resolveMissing: MissingValueResolver)
        (argv: string array)
        : CliArgs =
        let parseStrOpt arg = parseStrOpt arg argv

        let configValue key = key |> Option.bind (fun k -> getConfig k |> Option.bind norm)

        let resolve request err =
            resolveMissing request
            |> Option.bind norm
            |> Option.orElse request.DefaultValue
            |> Option.defaultWith err

        let requestValue arg configKey envVar fallbackDefault error =
            match parseStrOpt arg with
            | Some v -> v
            | None ->
                resolve
                    { Arg = arg
                      ConfigKey = configKey
                      EnvVar = envVar
                      DefaultValue =
                        (configValue configKey)
                        |> Option.orElse (envVar |> Option.bind (fun name -> getEnv name |> Option.bind norm))
                        |> Option.orElse fallbackDefault }
                    error

        let assignments =
            match parseStrOpt "assignments" with
            | Some v -> parseAssignMode v
            | None ->
                configValue (Some "assignments")
                |> Option.map parseAssignMode
                |> Option.defaultValue AssignMode.AssignNone

        let myName =
            match assignments with
            | AssignMode.AssignMe ->
                requestValue
                    "my-name"
                    (Some "myName")
                    None
                    None
                    (fun () -> failwith "Missing --my-name or config 'myName' when --assignments=me")
                |> Some
            | _ ->
                parseStrOpt "my-name"
                |> Option.orElse (configValue (Some "myName"))

        let boolWithConfig arg configKey defaultValue =
            let raw =
                match parseStrOpt arg with
                | Some v -> Some v
                | None -> configValue configKey

            raw
            |> Option.map parseBoolString
            |> Option.defaultValue defaultValue

        let requestWithDefault arg configKey fallback =
            requestValue arg configKey None (Some fallback) (fun () -> fallback)

        { siteId =
            requestValue
                "site-id"
                (Some "siteId")
                None
                None
                (fun () -> failwith "Missing --site-id or config 'siteId'")
          league =
            requestValue
                "league"
                (Some "league")
                None
                None
                (fun () -> failwith "Missing --league or config 'league'")
          venue =
            parseStrOpt "venue"
            |> Option.orElse (configValue (Some "venue"))
          tzId =
            requestWithDefault "tz" (Some "tz") "America/Chicago"
          dryRun = boolWithConfig "dry-run" (Some "dryRun") true
          assignments = assignments
          includeUnassigned = boolWithConfig "include-unassigned" (Some "includeUnassigned") true
          dedup = boolWithConfig "dedup" (Some "dedup") true
          canonicalizeVenues = boolWithConfig "canonicalize-venues" (Some "canonicalizeVenues") false
          myName = myName
          clientId =
            requestValue
                "client-id"
                None
                (Some "ASSIGNR_CLIENT_ID")
                None
                (fun () -> failwithf "Missing --client-id or %s" "ASSIGNR_CLIENT_ID")
          clientSecret =
            requestValue
                "client-secret"
                None
                (Some "ASSIGNR_CLIENT_SECRET")
                None
                (fun () -> failwithf "Missing --client-secret or %s" "ASSIGNR_CLIENT_SECRET")
          importPath =
            requestValue
                "import"
                (Some "importPath")
                None
                None
                (fun () -> failwith "Missing --import or config 'importPath'")
          importKind =
            requestValue
                "import-kind"
                (Some "importKind")
                None
                None
                (fun () -> failwith "Missing --import-kind or config 'importKind'")
            |> parseImportKind
          exportKind =
            requestValue
                "export-kind"
                (Some "exportKind")
                None
                None
                (fun () -> failwith "Missing --export-kind or config 'exportKind'")
            |> parseExportKind
          csvOutput =
            parseStrOpt "csv-output"
            |> Option.orElse (configValue (Some "csvOutput")) }

    let parseWithResolver getConfig getEnv resolver argv = parseCore getConfig getEnv resolver argv

    let parseWithSources getConfig getEnv argv = parseCore getConfig getEnv (fun _ -> None) argv

    let parse =
        parseWithSources
            (fun _ -> None)
            (System.Environment.GetEnvironmentVariable >> Option.ofObj)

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
