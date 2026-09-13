// Pipeline.fs
namespace AssignrImport

open System
open AssignrImport.Ports
open AssignrImport.Export
open AssignrImport
open AssignrImport.Core
open AssignrImport.Cli
open AssignrImport.Util
open AssignrImport.VenueMatch

module Pipeline =

    let logResult desc (results: 'a list) =
        Log.info "Found %d existing %s" results.Length desc
        results

    let canonicalizeVenues (resolve: VenueMatch.Resolver) (xs: GameInstance list) =
        xs
        |> List.map (fun inst ->
            match resolve inst.Details.Venue with
            | Some canon when not (Util.eqi canon inst.Details.Venue) ->
                { inst with
                    Details = { inst.Details with Venue = canon } }
            | _ -> inst)

    let runAsync (cli: CliArgs) =
        async {
            // 1) Import
            let importer: Ports.Importer =
                match cli.importKind with
                | ImportKind.Arbiter -> Import.Arbiter.read
                | ImportKind.GameOfficials -> Import.GameOfficials.read
                | ImportKind.GotSport -> Import.GotSport.read
                | ImportKind.Alliance -> Import.Alliance.read

            let raw = importer cli.importPath cli.myName

            // 2) Transform (per-source)
            let instances =
                match cli.importKind with
                | ImportKind.Arbiter -> raw |> List.collect (Transform.Arbiter.expand cli)
                | ImportKind.GameOfficials -> raw |> List.collect (Transform.GameOfficials.expand cli)
                | ImportKind.GotSport -> raw |> List.collect (Transform.GotSport.expand cli)
                | ImportKind.Alliance -> raw |> List.collect (Transform.Alliance.expand cli)

            let filteredInstances =
                if
                    cli.includeUnassigned
                    || cli.importKind = ImportKind.GameOfficials
                    || cli.importKind = ImportKind.Alliance
                then
                    // GameOfficials and Alliance imports never include assigned crews, so honor
                    // them even when --include-unassigned=false to avoid dropping the entire import.
                    instances
                else
                    let kept =
                        instances |> List.filter (fun inst -> not (Core.Pattern.isEmpty inst.Pattern))

                    if kept.Length <> instances.Length then
                        Log.info "Filtered out %d unassigned instance(s)" (instances.Length - kept.Length)

                    kept

            let! token =
                Http.getToken cli.clientId cli.clientSecret
                |> Async.AwaitTask

            use http = Http.mkClient token

            let! instances =
                if cli.canonicalizeVenues then
                    async {
                        let! venues =
                            Api.Assignr.listVenues http cli.siteId
                            |> Async.AwaitTask

                        let resolveVenue = VenueMatch.mkResolver venues 0.5
                        return canonicalizeVenues resolveVenue filteredInstances
                    }
                else
                    async { return filteredInstances }

            let tz = TimeZoneInfo.FindSystemTimeZoneById(cli.tzId)

            let! existing =
                if cli.dedup then
                    async {
                        let! leagueResult =
                            Api.Assignr.resolveLeagueIdByName http cli.siteId cli.league
                            |> Async.AwaitTask
                            |> Async.Catch

                        let leagueIdOpt =
                            match leagueResult with
                            | Choice1Of2 v -> v
                            | Choice2Of2 _ -> None

                        let! venueIdOpt =
                            match cli.venue with
                            | Some v ->
                                async {
                                    let! venueResult =
                                        Api.Assignr.resolveVenueIdByName http cli.siteId v
                                        |> Async.AwaitTask
                                        |> Async.Catch

                                    return
                                        match venueResult with
                                        | Choice1Of2 v -> v
                                        | Choice2Of2 _ -> None
                                }
                            | None -> async { return None }

                        let! games =
                            Api.Assignr.fetchAllGames http cli.siteId leagueIdOpt venueIdOpt
                            |> Async.AwaitTask

                        return logResult "games" games
                    }
                else
                    async { return [] }

            let planned: Ports.PlannedExport list =
                instances
                |> List.map (fun (inst: Core.GameInstance) ->
                    let key = Dedupe.canon tz inst.Details

                    { Instance = inst
                      Existing =
                        if not cli.dedup then
                            None
                        else
                            existing |> List.tryFind (Dedupe.matches key) })

            let exporter: Ports.Exporter =
                match cli.exportKind with
                | ExportKind.AssignrApiExport -> Assignr.mkApiExporter cli http
                | ExportKind.AssignrCsvExport -> AssignrCsv.mkCsvExporter cli

            exporter.Execute planned
        }

    let run (cli: CliArgs) =
        runAsync cli |> Async.RunSynchronously
