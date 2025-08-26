namespace AssignrImport

open System
open AssignrImport.Domain
open AssignrImport.Util
open AssignrImport.AssignrApi
open AssignrImport.Log
open System.Text.RegularExpressions

module Upsert =

    let private ageGroupRegex =
        Regex(
            @"(?i)\b(U\d{1,2}|Varsity|JV(?:[ -]?[AB])?|Freshman|Sophomore|Frosh(?:-|\s)?Soph)\b",
            RegexOptions.Compiled
        )

    let private normalizeAG (s: string) =
        let t = (if isNull s then "" else s).Trim()

        if Regex.IsMatch(t, @"(?i)^U\d{1,2}$") then
            t.ToUpperInvariant()
        else
            match t.Trim().ToLowerInvariant() with
            | "varsity"
            | "v" -> "Varsity"
            // Treat JVA/JVB variants simply as "JV" for scheduling purposes
            | "jv"
            | "jva"
            | "jv a"
            | "jv-a"
            | "jvb"
            | "jv b"
            | "jv-b" -> "JV"
            | "freshman"
            | "frosh" -> "Freshman"
            | "sophomore"
            | "soph" -> "Sophomore"
            // Optional: if you want a distinct label; otherwise you can map to "JV" or "Freshman"
            | "frosh-soph"
            | "frosh soph" -> "Freshman" // choose your preference
            | other -> other

    // Extract up to two age groups in the order they appear, ignoring everything else
    let private inferAgeGroups (comp: string) : string list =
        if String.IsNullOrWhiteSpace comp then
            []
        else
            ageGroupRegex.Matches(comp)
            |> Seq.cast<Match>
            |> Seq.map (fun m -> normalizeAG m.Value)
            |> Seq.distinct // keep first occurrence, preserve order
            |> Seq.truncate 2
            |> Seq.toList

    let private chooseAgeGroups (comp: string) : string list =
        match inferAgeGroups comp with
        | g1 :: g2 :: _ -> [ g1; g2 ]
        | [ g1 ] -> [ g1 ]
        | [] -> [ "Varsity" ] // sensible fallback

    let processFixture
        (tz: TimeZoneInfo)
        (allGames: ExistingGame list)
        (cli: Cli.T)
        (http: System.Net.Http.HttpClient)
        (idx: int)
        (f: Fixture)
        =
        try
            let homeName = if String.IsNullOrWhiteSpace f.Home then "TBA" else f.Home
            let awayName = if String.IsNullOrWhiteSpace f.Away then "TBA" else f.Away
            let venueName = f.Venue

            let firstStartLocal =
                if String.IsNullOrWhiteSpace f.Time then
                    DateTime.ParseExact(f.Date, "yyyy-MM-dd", null)
                else
                    DateTime.ParseExact($"{f.Date} {f.Time}", "yyyy-MM-dd HH:mm", null)

            let groups = chooseAgeGroups f.Competition

            let groupsToMake =
                match groups with
                | g1 :: g2 :: _ ->
                    let offsetMin = if Util.eqi g1 "Varsity" then 120 else 90
                    [ (g1, firstStartLocal); (g2, firstStartLocal.AddMinutes(float offsetMin)) ]
                | g1 :: _ -> [ (g1, firstStartLocal) ]
                | _ -> [ ("Varsity", firstStartLocal) ]

            let postOne (ageGroup: string, whenLocal: DateTime) =
                let startsAtUtc = Util.toUtc tz whenLocal

                let dup =
                    allGames
                    |> List.tryFind (fun g -> AssignrApi.isDup g (homeName, awayName, venueName, startsAtUtc, ageGroup))

                Log.info
                    "Fixture[%d]: %s %s  League=%s  Home=%s  Away=%s  Venue=%s  AgeGroup=%s  MyRole=%s"
                    idx
                    (whenLocal.ToString("yyyy-MM-dd"))
                    (whenLocal.ToString("HH:mm"))
                    cli.leagueName
                    homeName
                    awayName
                    venueName
                    ageGroup
                    (if String.IsNullOrWhiteSpace f.MyRole then "-" else f.MyRole)

                match dup with
                | Some gExisting ->
                    Log.info
                        "  -> SKIP create (duplicate found): gameId=%d start=%s home='%s' away='%s' venue='%s' age_group='%s'"
                        gExisting.Id
                        (gExisting.StartsAt.ToString("o"))
                        gExisting.HomeTeam
                        gExisting.AwayTeam
                        gExisting.Location
                        gExisting.AgeGroup
                // TODO: once Assignr confirms API, assign here as well (upsert semantics).
                | None ->
                    let payload: Domain.CreateGame =
                        { LeagueName = cli.leagueName
                          HomeTeamName = homeName
                          AwayTeamName = awayName
                          VenueName = venueName
                          LocalizedDate = Util.localizedDate whenLocal
                          LocalizedTime = Util.localizedTime whenLocal
                          AgeGroupName = ageGroup
                          Pattern = "Diagonal (3)"
                          Published = false
                          Notes = if isNull f.Notes then "" else f.Notes }

                    Log.info
                        "  -> %s create: date=%s time=%s age_group=%s"
                        (if cli.dryRun then "DRY-RUN" else "POST")
                        payload.LocalizedDate
                        payload.LocalizedTime
                        payload.AgeGroupName

                    if not cli.dryRun then
                        let newId =
                            AssignrApi.createGame http cli.siteId payload
                            |> Async.AwaitTask
                            |> Async.RunSynchronously

                        Log.info "  -> created gameId=%d" newId
            // TODO: once Assignr confirms API, attempt assignments here.

            groupsToMake |> List.iter postOne

        with ex ->
            Log.error "!! ERROR on fixture[%d]: %s" idx ex.Message
