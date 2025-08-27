// AssignrApi.fs
namespace AssignrImport.Api

open System
open System.Net.Http
open System.Text.Json
open AssignrImport
open AssignrImport.Http
open AssignrImport.Util
open AssignrImport.Ports
open AssignrImport.Core

module Assignr =

    // ---------- DTOs ----------
    type CreateGame =
        { league_name: string
          home_team_name: string
          away_team_name: string
          venue_name: string
          localized_date: string
          localized_time: string
          age_group_name: string
          pattern: string
          published: bool
          notes: string }

    // ---------- Leagues ----------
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

    /// Resolve league id (optional; if not found we dedupe against all games).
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
                Log.warn "League '%s' not found; scanning all games for dedupe" leagueName
                return None
        }

    // ---------- Existing games (for dedupe) ----------
    let private parseExistingGame (el: JsonElement) : Ports.ExistingGame option =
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

            let mutable acc: Ports.ExistingGame list = []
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

    // ---------- Create game ----------
    let createGame (http: HttpClient) (siteId: string) (leagueName: string) (inst: GameInstance) =
        let details = inst.Details

        let payload: CreateGame =
            { league_name = leagueName
              home_team_name = details.Home
              away_team_name = details.Away
              venue_name = details.Venue
              localized_date = Util.localizedDate details.Date
              localized_time = Util.localizedTime details.Date
              age_group_name = Core.AgeGroup.toString inst.AgeGroup
              pattern = "Diagonal (3)"
              published = false
              notes = details.Notes }

        let body = JsonSerializer.Serialize(payload, Http.jsonOptions)

        task {
            let! resp = postJson http (sprintf "sites/%s/games" siteId) body
            let d = JsonDocument.Parse(resp).RootElement
            return d.GetProperty("id").GetInt32()
        }
