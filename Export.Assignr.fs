namespace AssignrImport

open System
open System.Net.Http
open System.Text.Json
open System.Threading.Tasks
open AssignrImport.Core
open AssignrImport.Ports
open AssignrImport.Util
open AssignrImport.Http
open AssignrImport.Log

module Export =
    module Assignr =

        type CreateGame =
            { user_defined_id: string
              league_name: string
              home_team_name: string
              away_team_name: string
              venue_name: string
              localized_date: string
              localized_time: string
              age_group_name: string
              pattern: string
              published: bool
              notes: string }

        let private fetchAllPairs (http: HttpClient) (startRel: string) =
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
                    pairs |> List.tryFind (fun (_, n) -> eqi n leagueName) |> Option.map fst

                match matchId with
                | Some id ->
                    Log.info "Resolved league '%s' -> %d" leagueName id
                    return Some id
                | None ->
                    Log.warn "League '%s' not found; proceeding without filtering existing games" leagueName
                    return None
            }

        let private parseExistingGame (el: JsonElement) : ExistingGame option =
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

        let isDuplicate (tz: TimeZoneInfo) (existing: ExistingGame) (inst: GameInstance) =
            let startsAtUtc = Util.toUtc tz inst.StartLocal
            let nameEq a b = Util.eqi a b

            (existing.StartsAt = startsAtUtc)
            && nameEq existing.HomeTeam inst.Home
            && nameEq existing.AwayTeam inst.Away
            && (String.IsNullOrWhiteSpace(inst.Venue)
                || String.IsNullOrWhiteSpace(existing.Location)
                || nameEq existing.Location inst.Venue)
            && (String.IsNullOrWhiteSpace(existing.AgeGroup)
                || nameEq existing.AgeGroup (Core.AgeGroup.toAssignrName inst.AgeGroup))

        let createGame (http: HttpClient) (siteId: string) (leagueName: string) (inst: GameInstance) =
            let payload: CreateGame =
                { user_defined_id = inst.ID |> Option.defaultValue null
                  league_name = leagueName
                  home_team_name = inst.Home
                  away_team_name = inst.Away
                  venue_name = inst.Venue
                  localized_date = Util.localizedDate inst.StartLocal
                  localized_time = Util.localizedTime inst.StartLocal
                  age_group_name = Core.AgeGroup.toAssignrName inst.AgeGroup
                  pattern = "Diagonal (3)"
                  published = false
                  notes = inst.Notes }

            let body = System.Text.Json.JsonSerializer.Serialize(payload, Http.jsonOptions)

            task {
                let! resp = postJson http (sprintf "sites/%s/games" siteId) body
                let d = JsonDocument.Parse(resp).RootElement
                return d.GetProperty("id").GetInt32()
            }
