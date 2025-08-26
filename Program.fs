namespace AssignrImport

open System
open AssignrImport.Log
open AssignrImport.Domain
open AssignrImport.CliParse
open AssignrImport.Http
open AssignrImport.AssignrApi
open AssignrImport.Arbiter
open AssignrImport.Upsert

module Program =

    [<EntryPoint>]
    let main argv =
        try
            let cli = parse argv
            Log.info "Assignments mode: %A (my=%s)  dryRun=%b" cli.assignments cli.myName cli.dryRun

            let tz = TimeZoneInfo.FindSystemTimeZoneById(cli.tzId)

            let token =
                getToken cli.clientId cli.clientSecret
                |> Async.AwaitTask
                |> Async.RunSynchronously

            use http = mkClient token

            let leagueId =
                resolveLeagueIdByName http cli.siteId cli.leagueName
                |> Async.AwaitTask
                |> Async.RunSynchronously

            let allGames =
                fetchAllGames http cli.siteId leagueId
                |> Async.AwaitTask
                |> Async.RunSynchronously

            Log.info
                "Fetched %d existing games%s"
                allGames.Length
                (match leagueId with
                 | Some lid -> $" (league_id={lid})"
                 | None -> "")

            let fixtures = Arbiter.read cli.arbiterPath cli.myName
            Log.info "Loaded %d fixtures from TXT" fixtures.Length

            fixtures
            |> Array.iteri (fun idx fx -> processFixture tz allGames cli http idx fx)

            0
        with ex ->
            Log.error "Fatal: %s" (ex.ToString())
            1
