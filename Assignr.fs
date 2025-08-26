namespace AssignrImport

open System
open System.Text.Json
open System.Net.Http
open AssignrImport.Util
open AssignrImport.Domain
open AssignrImport.Http

module AssignrApi =

    let fetchAllPairs (http: HttpClient) (startRel: string) =
        task {
            let mutable url = startRel
            let mutable acc: (int * string) list = []
            let mutable keepGoing = true

            while keepGoing do
                let! doc = getJson http url
                let root = doc.RootElement

                let items: (int * string) list =
                    match tryProp root "_embedded" with
                    | Some emb ->
                        emb.EnumerateObject()
                        |> Seq.tryHead
                        |> Option.map (fun p ->
                            p.Value.EnumerateArray()
                            |> Seq.choose (fun it ->
                                match (tryProp it "id", getStringAny it [ "name"; "title" ]) with
                                | (Some idEl, Some nm) when idEl.ValueKind = JsonValueKind.Number ->
                                    Some(idEl.GetInt32(), nm)
                                | _ -> None))
                        |> Option.defaultValue Seq.empty
                        |> Seq.toList
                    | None -> []

                acc <- acc @ items

                let nextHref =
                    match tryProp root "_links" with
                    | Some lnks ->
                        match tryProp lnks "next" with
                        | Some n ->
                            match tryProp n "href" with
                            | Some v when v.ValueKind = JsonValueKind.String -> Some(v.GetString())
                            | _ -> None
                        | _ -> None
                    | _ -> None

                match nextHref with
                | Some u -> url <- u
                | None -> keepGoing <- false

            return acc
        }

    let resolveLeagueIdByName (http: HttpClient) (siteId: string) (leagueName: string) =
        task {
            let! pairs = fetchAllPairs http (sprintf "sites/%s/leagues" siteId)

            let matchId =
                pairs |> List.tryFind (fun (_, n) -> Util.eqi n leagueName) |> Option.map fst

            match matchId with
            | Some id ->
                Log.info "Resolved league '%s' -> %d" leagueName id
                return Some id
            | None ->
                Log.warn "League '%s' not found; proceeding without filtering existing games" leagueName
                return None
        }

    let parseExistingGame (el: JsonElement) : Domain.ExistingGame option =
        try
            let id = el.GetProperty("id").GetInt32()

            let starts =
                (tryProp el "start_time" |> Option.orElse (tryProp el "starts_at"))
                |> Option.bind (fun v ->
                    if v.ValueKind = JsonValueKind.String then
                        Some(v.GetString())
                    else
                        None)
                |> Option.defaultWith (fun () -> failwith "no start_time")

            let dto =
                DateTimeOffset.Parse(starts, null, Globalization.DateTimeStyles.RoundtripKind)

            let home =
                getStringAny el [ "home_team"; "home_team_name" ] |> Option.defaultValue ""

            let away =
                getStringAny el [ "away_team"; "away_team_name" ] |> Option.defaultValue ""

            let loc =
                getStringAny el [ "venue_name"; "venue"; "field"; "subvenue" ]
                |> Option.defaultValue ""

            let ag = getStringAny el [ "age_group"; "age_group_name" ] |> Option.defaultValue ""

            Some
                { Id = id
                  StartsAt = dto
                  HomeTeam = home
                  AwayTeam = away
                  Location = loc
                  AgeGroup = ag }
        with _ ->
            None

    let fetchAllGames (http: HttpClient) (siteId: string) (leagueId: int option) =
        task {
            let mutable url =
                match leagueId with
                | Some lid -> sprintf "sites/%s/games?search[league_id]=%d&limit=50" siteId lid
                | None -> sprintf "sites/%s/games?limit=50" siteId

            let mutable acc: ExistingGame list = []
            let mutable keepGoing = true

            while keepGoing do
                let! doc = getJson http url
                let root = doc.RootElement

                let items =
                    match tryProp root "_embedded" with
                    | Some emb when emb.TryGetProperty("games") |> fst ->
                        emb.GetProperty("games").EnumerateArray()
                        |> Seq.choose parseExistingGame
                        |> Seq.toList
                    | _ -> []

                acc <- acc @ items

                let nextHref =
                    match tryProp root "_links" with
                    | Some lnks when lnks.TryGetProperty("next") |> fst ->
                        Some(lnks.GetProperty("next").GetProperty("href").GetString())
                    | _ -> None

                match nextHref with
                | Some u -> url <- u
                | None -> keepGoing <- false

            return acc
        }

    let isDup (existing: ExistingGame) (homeName, awayName, location, startsAtUtc: DateTimeOffset, ageGroup: string) =
        let nameEq a b = Util.eqi a b

        (existing.StartsAt = startsAtUtc)
        && nameEq existing.HomeTeam homeName
        && nameEq existing.AwayTeam awayName
        && (String.IsNullOrWhiteSpace(location)
            || String.IsNullOrWhiteSpace(existing.Location)
            || nameEq existing.Location location)
        && (String.IsNullOrWhiteSpace(existing.AgeGroup)
            || String.IsNullOrWhiteSpace(ageGroup)
            || nameEq existing.AgeGroup ageGroup)

    let createGame (http: HttpClient) (siteId: string) (payload: Domain.CreateGame) =
        task {
            let body = JsonSerializer.Serialize(payload, jsonOptions)
            let! resp = postJson http (sprintf "sites/%s/games" siteId) body

            let id =
                let d = JsonDocument.Parse(resp).RootElement
                d.GetProperty("id").GetInt32()

            return id
        }

    // Assignments disabled (awaiting Assignr guidance)
    let assignUsersToGame (_cli: Cli.T) (_http: HttpClient) (_gameId: int) (_pairs: (int * string) list) =
        task {
            Log.warn "Assignments API disabled (awaiting Assignr guidance). Skipping assignments for game %d." _gameId
            return ()
        }

    // 3) Iterative resolveMyUserIdForSite (no let rec)
    let resolveMyUserIdForSite (http: HttpClient) (siteId: string) (myName: string) =
        task {
            let siteIdInt =
                match Int32.TryParse siteId with
                | true, v -> v
                | _ -> -1

            let mutable url = "current_account/users?limit=50"
            let mutable found: int option = None
            let mutable keepGoing = true

            while keepGoing do
                let! doc = getJson http url
                let root = doc.RootElement

                let users =
                    match Util.tryProp root "_embedded" with
                    | Some emb when emb.TryGetProperty("users") |> fst ->
                        emb.GetProperty("users").EnumerateArray() |> Seq.toList
                    | _ -> []

                let pick =
                    users
                    |> List.tryPick (fun u ->
                        let first = (Util.getStringAny u [ "first_name" ]) |> Option.defaultValue ""
                        let last = (Util.getStringAny u [ "last_name" ]) |> Option.defaultValue ""
                        let full = (first + " " + last).Trim()

                        let site =
                            match u.TryGetProperty("_embedded") with
                            | true, emb2 when emb2.TryGetProperty("site") |> fst ->
                                let s = emb2.GetProperty("site")

                                match s.TryGetProperty("id") with
                                | true, id when id.ValueKind = JsonValueKind.Number -> Some(id.GetInt32())
                                | _ -> None
                            | _ -> None

                        match site with
                        | Some sid when sid = siteIdInt && Util.eqi full myName -> Some(u.GetProperty("id").GetInt32())
                        | _ -> None)

                match pick with
                | Some id ->
                    found <- Some id
                    keepGoing <- false
                | None ->
                    let nextHref =
                        match Util.tryProp root "_links" with
                        | Some lnks when lnks.TryGetProperty("next") |> fst ->
                            Some(lnks.GetProperty("next").GetProperty("href").GetString())
                        | _ -> None

                    match nextHref with
                    | Some u' -> url <- u'
                    | None -> keepGoing <- false

            return found
        }

    let resolveManyUsers (http: HttpClient) (siteId: string) (names: string list) : (int * string) list =
        let pairs =
            fetchAllPairs http (sprintf "sites/%s/users" siteId)
            |> Async.AwaitTask
            |> Async.RunSynchronously

        names
        |> List.choose (fun n ->
            pairs
            |> List.tryFind (fun (_, nn) -> Util.eqi nn n)
            |> Option.map (fun (id, _) -> (id, n)))
