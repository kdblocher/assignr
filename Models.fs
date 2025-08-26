namespace AssignrImport

open System
open System.Text.Json.Serialization

module Domain =

    type AssignMode =
        | AssignNone
        | AssignMe
        | AssignAll

    type Fixture =
        { Competition: string
          Venue: string
          Date: string
          Time: string
          Home: string
          Away: string
          Notes: string
          MyRole: string
          Officials: (string * string) array } // (Role, Name)

    // For POST /sites/{id}/games
    type CreateGame =
        { [<JsonPropertyName("league_name")>]
          LeagueName: string
          [<JsonPropertyName("home_team_name")>]
          HomeTeamName: string
          [<JsonPropertyName("away_team_name")>]
          AwayTeamName: string
          [<JsonPropertyName("venue_name")>]
          VenueName: string
          [<JsonPropertyName("localized_date")>]
          LocalizedDate: string
          [<JsonPropertyName("localized_time")>]
          LocalizedTime: string
          [<JsonPropertyName("age_group_name")>]
          AgeGroupName: string
          [<JsonPropertyName("pattern")>]
          Pattern: string
          [<JsonPropertyName("published")>]
          Published: bool
          [<JsonPropertyName("notes")>]
          Notes: string }

    type ExistingGame =
        { Id: int
          StartsAt: DateTimeOffset
          HomeTeam: string
          AwayTeam: string
          Location: string
          AgeGroup: string }

    type LinkRef =
        { [<JsonPropertyName("href")>]
          Href: string }

    type AssignmentLinks =
        { [<JsonPropertyName("self")>]
          Self: LinkRef }

    type AssignmentItem =
        { [<JsonPropertyName("id")>]
          Id: int
          [<JsonPropertyName("position")>]
          Position: string
          [<JsonPropertyName("position_abbreviation")>]
          Abbrev: string
          [<JsonPropertyName("assigned")>]
          Assigned: bool
          [<JsonPropertyName("sort_order")>]
          SortOrder: int
          [<JsonPropertyName("lock_version")>]
          LockVersion: int
          [<JsonPropertyName("_links")>]
          Links: AssignmentLinks }

    type GameEmbedded =
        { [<JsonPropertyName("assignments")>]
          Assignments: AssignmentItem[] }

    type GameResponse =
        { [<JsonPropertyName("id")>]
          Id: int
          [<JsonPropertyName("lock_version")>]
          LockVersion: int
          [<JsonPropertyName("_embedded")>]
          Embedded: GameEmbedded }

module Cli =
    type T =
        { siteId: string
          arbiterPath: string
          leagueName: string
          tzId: string
          dryRun: bool
          assignments: Domain.AssignMode
          myName: string
          clientId: string
          clientSecret: string
          dateFrom: System.DateTime option
          dateTo: System.DateTime option }
