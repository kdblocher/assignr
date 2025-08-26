namespace AssignrImport

open System
open AssignrImport.Log
open AssignrImport.Domain

module CliParse =
    let private asOpt (s: string) =
        if String.IsNullOrWhiteSpace s then None else Some s

    let parse (argv: string[]) : Cli.T =
        let look (k: string) =
            argv
            |> Array.tryFind (fun a -> a.StartsWith(k + "="))
            |> Option.map (fun a -> a.Substring(k.Length + 1))

        let req name =
            match look ("--" + name) with
            | Some v when not (String.IsNullOrWhiteSpace v) -> v
            | _ -> failwithf "Missing --%s" name

        let parseDateOpt name =
            look ("--" + name)
            |> Option.bind (fun s ->
                match DateTime.TryParse(s) with
                | true, d -> Some d
                | _ -> None)

        let assignMode =
            match look "--assignments" |> Option.defaultValue "none" with
            | s when s.Equals("none", StringComparison.OrdinalIgnoreCase) -> AssignNone
            | s when s.Equals("me", StringComparison.OrdinalIgnoreCase) -> AssignMe
            | s when s.Equals("all", StringComparison.OrdinalIgnoreCase) -> AssignAll
            | other -> failwithf "Unknown --assignments=%s (use none|me|all)" other

        { siteId = req "site-id"
          arbiterPath = req "arbiter"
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
          dateFrom = parseDateOpt "date-from"
          dateTo = parseDateOpt "date-to" }
