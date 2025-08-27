// Export.Assignr.fs
namespace AssignrImport.Export

open System.Net.Http
open AssignrImport

module Assignr =

    /// API exporter: create only items where Existing=None; log duplicates.
    let mkApiExporter (cli: AssignrImport.Cli.CliArgs) (http: HttpClient) : Ports.Exporter =
        { Execute =
            fun planned ->
                for p in planned do
                    let inst = p.Instance

                    Log.info
                        "Game: %s %s | %s vs %s @ %s | %s"
                        (inst.StartLocal.ToString("yyyy-MM-dd"))
                        (inst.StartLocal.ToString("h:mm tt"))
                        inst.Home
                        inst.Away
                        inst.Venue
                        (Core.AgeGroup.toAssignrName inst.AgeGroup)



                    match p.Existing with
                    | Some ex ->
                        Log.info
                            "  -> SKIP create (duplicate): gameId=%d start=%s home='%s' away='%s' venue='%s' age_group='%s'"
                            ex.Id
                            (ex.StartsAt.ToString("o"))
                            ex.HomeTeam
                            ex.AwayTeam
                            ex.Location
                            ex.AgeGroup
                    | None ->
                        if cli.dryRun then
                            Log.info "  -> DRY-RUN create"
                        else
                            let newId =
                                Api.Assignr.createGame http cli.siteId cli.leagueName inst
                                |> Async.AwaitTask
                                |> Async.RunSynchronously

                            Log.info "  -> created gameId=%d" newId

                    match p.Assigned with
                    | _ :: _ ->
                        Log.warn
                            "  -> assignments provided (%d) — API exporter ignores for now (TODO)"
                            p.Assigned.Length
                    | [] -> () }
