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
          myName: string
          clientId: string
          clientSecret: string
          importKind: string // "arbiter"
          importPath: string }

    let parse (argv: string[]) : CliArgs =
        // return Some value only if present AND non-blank
        let lookOpt (k: string) =
            argv
            |> Array.tryFind (fun a -> a.StartsWith(k + "="))
            |> Option.bind (fun a ->
                let v = a.Substring(k.Length + 1)
                if String.IsNullOrWhiteSpace v then None else Some v)

        let req name =
            match lookOpt ("--" + name) with
            | Some v -> v
            | None -> failwithf "Missing --%s" name

        let envOr name envVar =
            match lookOpt ("--" + name) with
            | Some v -> v
            | None ->
                let v = System.Environment.GetEnvironmentVariable envVar

                if System.String.IsNullOrWhiteSpace v then
                    failwithf "Missing --%s or %s" name envVar

                v

        let assignMode =
            match lookOpt "--assignments" |> Option.defaultValue "none" with
            | s when s.Equals("none", System.StringComparison.OrdinalIgnoreCase) -> AssignMode.AssignNone
            | s when s.Equals("me", System.StringComparison.OrdinalIgnoreCase) -> AssignMode.AssignMe
            | s when s.Equals("all", System.StringComparison.OrdinalIgnoreCase) -> AssignMode.AssignAll
            | other -> failwithf "Unknown --assignments=%s (use none|me|all)" other

        { siteId = req "site-id"
          leagueName = req "league-name"
          tzId = lookOpt "--tz" |> Option.defaultValue "America/Chicago"
          dryRun =
            lookOpt "--dry-run"
            |> Option.map (fun v -> v.ToLowerInvariant() = "true")
            |> Option.defaultValue true
          assignments = assignMode
          myName = req "my-name"
          clientId = envOr "client-id" "ASSIGNR_CLIENT_ID"
          clientSecret = envOr "client-secret" "ASSIGNR_CLIENT_SECRET"
          importKind = lookOpt "--import-kind" |> Option.defaultValue "arbiter"
          importPath = req "import" }

    let private mask (s: string) =
        if String.IsNullOrWhiteSpace s then
            "(empty)"
        else
            let len = s.Length

            if len <= 4 then
                String.replicate len "*"
            else
                s.Substring(0, 2) + String.replicate (len - 4) "*" + s.Substring(len - 2)

    /// Human-friendly, redacted dump of the parsed CLI config
    let toLogString (c: CliArgs) =
        sprintf
            "\nsiteId=%s\nleagueName=%s\ntzId=%s\ndryRun=%b\nassignments=%A\nmyName=%s\nimportKind=%s\nimportPath=%s\nclientId=%s\nclientSecret=%s\n"
            c.siteId
            c.leagueName
            c.tzId
            c.dryRun
            c.assignments
            c.myName
            c.importKind
            c.importPath
            (mask c.clientId)
            (mask c.clientSecret)
