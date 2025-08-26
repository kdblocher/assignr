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
        let look (k: string) =
            argv
            |> Array.tryFind (fun a -> a.StartsWith(k + "="))
            |> Option.map (fun a -> a.Substring(k.Length + 1))

        let req name =
            match look ("--" + name) with
            | Some v when not (String.IsNullOrWhiteSpace v) -> v
            | _ -> failwithf "Missing --%s" name

        let assignMode =
            match look "--assignments" |> Option.defaultValue "none" with
            | s when s.Equals("none", StringComparison.OrdinalIgnoreCase) -> AssignMode.AssignNone
            | s when s.Equals("me", StringComparison.OrdinalIgnoreCase) -> AssignMode.AssignMe
            | s when s.Equals("all", StringComparison.OrdinalIgnoreCase) -> AssignMode.AssignAll
            | other -> failwithf "Unknown --assignments=%s (use none|me|all)" other

        { siteId = req "site-id"
          leagueName = req "league-name"
          tzId = look "--tz" |> Option.defaultValue "America/Chicago"
          dryRun =
            look "--dry-run"
            |> Option.map (fun v -> v.ToLowerInvariant() = "true")
            |> Option.defaultValue true
          assignments = assignMode
          myName = req "my-name"
          clientId =
            look "--client-id"
            |> Option.defaultValue (Environment.GetEnvironmentVariable "ASSIGNR_CLIENT_ID")
          clientSecret =
            look "--client-secret"
            |> Option.defaultValue (Environment.GetEnvironmentVariable "ASSIGNR_CLIENT_SECRET")
          importKind = look "--import-kind" |> Option.defaultValue "arbiter"
          importPath = req "import" }
