namespace AssignrImport

open System
open AssignrImport.Log
open AssignrImport.Core
open AssignrImport.Ports
open AssignrImport.Http
open AssignrImport.Import
open AssignrImport.Export
open AssignrImport.Transform

module Pipeline =

    let run (cli: Cli.CliArgs) =
        let tz = TimeZoneInfo.FindSystemTimeZoneById(cli.tzId)

        let token =
            Http.getToken cli.clientId cli.clientSecret
            |> Async.AwaitTask
            |> Async.RunSynchronously

        use http = Http.mkClient token

        let leagueIdOpt =
            Export.Assignr.resolveLeagueIdByName http cli.siteId cli.leagueName
            |> Async.AwaitTask
            |> Async.RunSynchronously

        let existing =
            Export.Assignr.fetchAllGames http cli.siteId leagueIdOpt
            |> Async.AwaitTask
            |> Async.RunSynchronously

        Log.info
            "Fetched %d existing games%s"
            existing.Length
            (match leagueIdOpt with
             | Some lid -> $" (league_id={lid})"
             | None -> "")

        let exporter: Ports.Exporter =
            { FetchExisting = (fun () -> existing)
              IsDuplicate = Export.Assignr.isDuplicate tz
              Create =
                Export.Assignr.createGame http cli.siteId cli.leagueName
                >> Async.AwaitTask
                >> Async.RunSynchronously }

        let importer: Ports.Importer =
            match cli.importKind.ToLowerInvariant() with
            | "arbiter" -> Import.Arbiter.read
            | x -> failwithf "Unknown importer '%s'" x

        let raw = importer cli.importPath cli.myName
        Log.info "Loaded %d fixtures from %s" raw.Length cli.importKind

        raw
        |> List.collect Transform.expand
        |> List.sortBy (fun g -> g.StartLocal, g.Venue, g.Home, g.Away)
        |> List.iteri (fun idx inst ->
            Log.info
                "Fixture[%d]: %s %s %s League=%s Home=%s Away=%s Venue=%s AgeGroup=%s"
                idx
                (inst.ID |> Option.defaultValue "<none>")
                (inst.StartLocal.ToString("yyyy-MM-dd"))
                (inst.StartLocal.ToString("HH:mm"))
                cli.leagueName
                inst.Home
                inst.Away
                inst.Venue
                (Core.AgeGroup.toAssignrName inst.AgeGroup)

            let dup =
                exporter.FetchExisting() |> List.tryFind (fun g -> exporter.IsDuplicate g inst)

            match dup with
            | Some gExisting ->
                Log.info
                    "  -> SKIP create (duplicate): gameId=%d start=%s home='%s' away='%s' venue='%s' age_group='%s'"
                    gExisting.Id
                    (gExisting.StartsAt.ToString("o"))
                    gExisting.HomeTeam
                    gExisting.AwayTeam
                    gExisting.Location
                    gExisting.AgeGroup
            | None ->
                if cli.dryRun then
                    Log.info "  -> DRY-RUN create"
                else
                    let newId = exporter.Create inst
                    Log.info "  -> created gameId=%d" newId)
