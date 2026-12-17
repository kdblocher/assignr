// AssignrApi.fs
namespace AssignrImport.Api

open System
open System.Net.Http
open System.Text.Json
open System.Threading.Tasks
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
          pattern_name: string
          gender_name: string
          subvenue: string
          user_defined_id: string
          is_public: string
          public_note_text: string }

    let private tryGetInt (el: JsonElement) (name: string) =
        match tryProp el name with
        | Some v when v.ValueKind = JsonValueKind.Number -> Some(v.GetInt32())
        | _ -> None

    let private ensureQueryParam (url: string) (key: string) (value: string) =
        if url.IndexOf(key + "=", System.StringComparison.OrdinalIgnoreCase) >= 0 then
            url
        else
            url + (if url.Contains("?") then "&" else "?") + key + "=" + value

    // Helper: "sites/{id}/leagues?limit=50" -> "leagues"
    let private collectionNameFrom (rel: string) =
        let path = rel.Split('?').[0].TrimEnd('/')
        path.Substring(path.LastIndexOf('/') + 1)

    // Parse a generic (id * name) pair where name may be "name" or "title"
    let private parseIdNamePair (el: JsonElement) : (int * string) option =
        match tryProp el "id", findStr el [ "name"; "title" ] with
        | Some idEl, Some nm when idEl.ValueKind = JsonValueKind.Number -> Some(idEl.GetInt32(), nm)
        | _ -> None

    let fetchAllPaged<'T>
        (http: HttpClient)
        (baseQuery: string)
        (embeddedCollection: string)
        (limit: int)
        (parseItem: JsonElement -> 'T option)
        =
        task {
            let mutable page = 1
            let mutable keepGoing = true
            let acc = System.Collections.Generic.List<'T>()

            while keepGoing do
                let url = sprintf "%s&page=%d" baseQuery page
                // Optional: log per page
                // Log.info "GET %s" url

                try
                    let! doc = getJson http url
                    let root = doc.RootElement

                    // Extract items
                    let items =
                        match tryProp root "_embedded" with
                        | Some emb when emb.TryGetProperty(embeddedCollection) |> fst ->
                            emb.GetProperty(embeddedCollection).EnumerateArray()
                            |> Seq.choose parseItem
                            |> Seq.toArray
                        | _ -> [||]

                    if items.Length > 0 then
                        acc.AddRange(items)

                    // Stopping rules:
                    // 1) page metadata says we're at the end
                    let doneByMeta =
                        match tryProp root "page" with
                        | Some pg ->
                            match tryGetInt pg "current_page", tryGetInt pg "pages" with
                            | Some cur, Some total when total > 0 -> cur >= total
                            | _ -> false
                        | None -> false

                    // 2) fewer than 'limit' items on this page
                    let doneByCount = items.Length < limit

                    if doneByMeta || doneByCount then
                        keepGoing <- false
                    else
                        page <- page + 1

                with
                // Some tenants return 404 when you ask beyond the last page → treat as end.
                | :? HttpRequestException as ex when ex.Message.Contains(" 404") -> keepGoing <- false
                | :? AggregateException as aex when
                    aex.InnerException
                    |> Option.ofObj
                    |> Option.exists (fun inner -> inner.Message.Contains(" 404"))
                    ->
                    keepGoing <- false

            return acc |> Seq.toList
        }

    let private fetchLeagues (http: HttpClient) (startRel: string) =
        task {
            let limit = 50
            let baseQuery = ensureQueryParam startRel "limit" (string limit)
            let collection = collectionNameFrom startRel
            return! fetchAllPaged http baseQuery collection limit parseIdNamePair
        }

    let private fetchVenues (http: HttpClient) (startRel: string) =
        task {
            let limit = 50
            let baseQuery = ensureQueryParam startRel "limit" (string limit)
            let collection = collectionNameFrom startRel
            return! fetchAllPaged http baseQuery collection limit parseIdNamePair
        }

    let listVenues (http: HttpClient) (siteId: string) =
        // fetchVenues is already implemented privately; reuse it
        fetchVenues http (sprintf "sites/%s/venues" siteId)

    /// Resolve league id (optional; if not found we dedupe against all games).
    let resolveLeagueIdByName (http: HttpClient) (siteId: string) (leagueName: string) =
        task {
            let! pairs = fetchLeagues http (sprintf "sites/%s/leagues" siteId)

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

    let resolveVenueIdByName (http: HttpClient) (siteId: string) (name: string) =
        task {
            let! pairs = fetchVenues http (sprintf "sites/%s/venues" siteId)

            let matchVal = pairs |> List.tryFind (fun (_, n) -> eqi n name) |> Option.map fst

            match matchVal with
            | Some id ->
                Log.info "Resolved venue '%s' -> %d" name id
                return Some id
            | None ->
                Log.warn "Venue '%s' not found" name
                return None
        }

    // ---------- Existing games (for dedupe) ----------
    let private parseExistingGame (el: JsonElement) : Ports.ExistingGame option =
        try
            let id = el.GetProperty("user_defined_id").GetString() |> Option.ofObj |> Option.defaultValue ""

            let starts =
                (tryProp el "start_time" |> Option.orElse (tryProp el "starts_at"))
                |> Option.bind (fun v ->
                    if v.ValueKind = JsonValueKind.String then
                        Option.ofObj (v.GetString())
                    else
                        None)
                |> Option.defaultWith (fun () -> failwith "no start_time")

            let dto =
                DateTimeOffset.Parse(starts, Globalization.CultureInfo.InvariantCulture, Globalization.DateTimeStyles.RoundtripKind)

            let home = findStr el [ "home_team"; "home_team_name" ] |> Option.defaultValue ""
            let away = findStr el [ "away_team"; "away_team_name" ] |> Option.defaultValue ""
            let venue = findStr el [ "venue_name"; "venue" ] |> Option.defaultValue ""
            let subVenue = findStr el [ "field"; "subvenue" ] |> Option.defaultValue ""
            let ag = findStr el [ "age_group"; "age_group_name" ] |> Option.defaultValue ""

            Some
                { Id = id
                  Date = dto
                  Home = home
                  Away = away
                  Venue = venue
                  SubVenue = subVenue
                  AgeGroup = ag }
        with _ ->
            None

    let fetchAllGames (http: HttpClient) (siteId: string) (leagueIdOpt: int option) (venueOpt: int option) =
        task {
            let limit = 50

            let query = $"sites/{siteId}/games"

            let query =
                match leagueIdOpt with
                | Some lid -> ensureQueryParam query "search[league_id]" (string lid)
                | None -> query

            let query =
                match venueOpt with
                | Some vid -> ensureQueryParam query "search[venue_id]" (string vid)
                | None -> query

            let query = ensureQueryParam query "limit" (string limit)
            return! fetchAllPaged http query "games" limit parseExistingGame
        }

    // ---------- Create game ----------
    let createGamePayload (leagueName: string) (publish: bool) (inst: GameInstance) : CreateGame =
        let details = inst.Details

        { league_name = leagueName
          home_team_name = details.Home
          away_team_name = details.Away
          venue_name = details.Venue
          localized_date = Util.localizedDate details.Date
          localized_time = Util.localizedTime details.Date
          age_group_name = Core.AgeGroup.toString inst.AgeGroup
          pattern_name = Pattern.toAssignrName inst.Pattern
          gender_name = Gender.toString details.Gender
          subvenue = details.SubVenue
          user_defined_id = details.ID
          is_public = (if publish then "true" else "false")
          public_note_text = details.Notes }

    let createGame (http: HttpClient) (siteId: string) (leagueName: string) (publish: bool) (inst: GameInstance) =
        let payload = createGamePayload leagueName publish inst
        let body = JsonSerializer.Serialize(payload, Http.jsonOptions)

        task {
            let! resp = postJson http (sprintf "sites/%s/games" siteId) body
            let d = JsonDocument.Parse(resp).RootElement
            return d.GetProperty("id").GetInt32()
        }
