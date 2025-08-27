// Pipeline.fs
namespace AssignrImport

open System
open System.Net.Http
open AssignrImport.Log
open AssignrImport.Ports
open AssignrImport.Import
open AssignrImport.Export
open AssignrImport.Transform
open AssignrImport.Http

module Pipeline =

    let private decideAssignments (cli: Cli.CliArgs) (inst: Core.GameInstance) : (Core.Role * string) list =
        let distinct = inst.Officials |> List.map (fun o -> o.Name.Trim()) |> List.distinct
        let uniqueCount = distinct.Length

        match cli.assignments with
        | AssignNone -> []
        | AssignMe ->
            match inst.Officials |> List.tryFind (fun o -> Util.eqi o.Name cli.myName) with
            | None -> []
            | Some me ->
                match uniqueCount, inst.AgeGroup, me.Role with
                // If exactly 2 officials total -> I work every instance
                | 2, _, _ -> [ (me.Role, cli.myName) ]
                // If >=3: AR works JV; R works Varsity
                | _, Core.AgeGroup.JV, Core.Role.AssistantReferee -> [ (Core.Role.AssistantReferee, cli.myName) ]
                | _, Core.AgeGroup.Varsity, Core.Role.Referee -> [ (Core.Role.Referee, cli.myName) ]
                | _ -> []
        | AssignAll ->
            match inst.AgeGroup, uniqueCount with
            | Core.AgeGroup.JV, n when n >= 3 ->
                // Assistants only on JV when 3+ officials
                inst.Officials
                |> List.choose (fun o ->
                    match o.Role with
                    | Core.Role.AssistantReferee -> Some(Core.Role.AssistantReferee, o.Name)
                    | _ -> None)
            | _ ->
                // Otherwise everyone (R first will be enforced by CSV exporter ordering)
                inst.Officials |> List.map (fun o -> (o.Role, o.Name))

    let run (cli: Cli.CliArgs) =
        // 1) Import
        let importer: Ports.Importer =
            match cli.importKind with
            | ImportKind.Arbiter -> Import.Arbiter.read

        let raw = importer cli.importPath cli.myName
        Log.info "Loaded %d fixtures from %A" raw.Length cli.importKind

        let instances =
            raw
            |> List.collect Transform.expand
            |> List.sortBy (fun g -> g.StartLocal, g.Venue, g.Home, g.Away)

        // 2) Always dedupe via Assignr API
        let tz = TimeZoneInfo.FindSystemTimeZoneById(cli.tzId)

        let token =
            Http.getToken cli.clientId cli.clientSecret
            |> Async.AwaitTask
            |> Async.RunSynchronously

        use http = Http.mkClient token

        // Resolve league id to narrow search
        let leagueIdOpt =
            Api.Assignr.resolveLeagueIdByName http cli.siteId cli.leagueName
            |> Async.AwaitTask
            |> Async.Catch
            |> Async.RunSynchronously
            |> function
                | Choice1Of2 v -> v
                | Choice2Of2 _ ->
                    Log.warn "Could not resolve league id for '%s'; dedupe will scan all games" cli.leagueName
                    None

        let existing =
            Api.Assignr.fetchAllGames http cli.siteId leagueIdOpt
            |> Async.AwaitTask
            |> Async.RunSynchronously

        Log.info
            "Fetched %d existing games%s"
            existing.Length
            (match leagueIdOpt with
             | Some lid -> $" (league_id={lid})"
             | None -> "")

        // 3) Build planned exports using shared predicate
        let planned: Ports.PlannedExport list =
            instances
            |> List.map (fun inst ->
                let key = Dedupe.canon tz inst

                let ex =
                    existing
                    |> List.tryFind (fun e ->
                        Dedupe.matches key e.StartsAt e.HomeTeam e.AwayTeam e.Location e.AgeGroup)

                let assigned = decideAssignments cli inst

                { Ports.PlannedExport.Instance = inst
                  Existing = ex
                  Assigned = assigned })

        // 4) Choose exporter and execute
        let exporter: Ports.Exporter =
            match cli.exportKind with
            | AssignrApiExport -> Assignr.mkApiExporter cli http
            | AssignrCsvExport -> AssignrCsv.mkCsvExporter cli

        exporter.Execute planned
