namespace AssignrImport

open System
open AssignrImport.Core
open AssignrImport.Util

module Dedupe =
    type Canon =
        { StartsAtUtc: DateTimeOffset
          Home: string
          Away: string
          VenueOpt: string option
          AgeOpt: string option }

    let private normOpt (s: string) =
        if String.IsNullOrWhiteSpace s then None else Some(s.Trim())

    let canon (tz: TimeZoneInfo) (g: GameInstance) : Canon =
        let details = g.Details

        { StartsAtUtc = Util.toUtc tz details.Date
          Home = details.Home.Trim()
          Away = details.Away.Trim()
          VenueOpt = normOpt details.Venue
          AgeOpt = Core.AgeGroup.toString g.AgeGroup |> normOpt }

    /// Compare pipeline's canonical game with an Assignr existing row
    let matches
        (canonG: Canon)
        (existingStartsAt: DateTimeOffset)
        (existingHome: string)
        (existingAway: string)
        (existingVenue: string)
        (existingAge: string)
        =
        let eq = Util.eqi

        existingStartsAt = canonG.StartsAtUtc
        && eq existingHome canonG.Home
        && eq existingAway canonG.Away
        && (canonG.VenueOpt.IsNone
            || String.IsNullOrWhiteSpace existingVenue
            || eq existingVenue canonG.VenueOpt.Value)
        && (canonG.AgeOpt.IsNone
            || String.IsNullOrWhiteSpace existingAge
            || eq existingAge canonG.AgeOpt.Value)
