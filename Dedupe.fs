namespace AssignrImport

open System
open AssignrImport.Core
open AssignrImport.Util
open AssignrImport.Ports

module Dedupe =
    type Canon =
        { ID: string option
          Date: DateTimeOffset
          Home: string
          Away: string
          Venue: string option
          SubVenue: string option }

    let private normOpt (s: string) =
        if String.IsNullOrWhiteSpace s then None else Some(s.Trim())

    let private eqio b =
        Option.map (fun a -> String.IsNullOrWhiteSpace b || eqi a b)
        >> Option.defaultValue true

    let canon (tz: TimeZoneInfo) (details: GameDetails) : Canon =
        { ID = normOpt details.ID
          Date = toUtc tz details.Date
          Home = details.Home.Trim()
          Away = details.Away.Trim()
          Venue = normOpt details.Venue
          SubVenue = normOpt details.SubVenue }

    /// Compare pipeline's canonical game with an Assignr existing row
    let matches (canon: Canon) (game: ExistingGame) =
        match canon.ID with
        | Some id -> id = game.Id
        | None ->
            game.Date = canon.Date
            && eqi game.Home canon.Home
            && eqi game.Away canon.Away
            && eqio game.Venue canon.Venue
            && eqio game.SubVenue canon.SubVenue
