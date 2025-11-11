module AssignrImport.Tests.DedupeTests

open System
open Expecto
open AssignrImport
open AssignrImport.Core
open AssignrImport.Ports

let private mkDetails id venue subVenue date home away =
    { ID = id
      Venue = venue
      SubVenue = subVenue
      Date = date
      Gender = Gender.Unknown
      Home = home
      Away = away
      Notes = "" }

let private mkExisting id date home away venue subVenue =
    { Id = id
      Date = date
      Home = home
      Away = away
      Venue = venue
      SubVenue = subVenue
      AgeGroup = "" }

let private canonTests =
    testList
        "Dedupe.canon"
        [ testCase "normalizes strings and converts time" (fun _ ->
              let tz = TimeZoneInfo.FindSystemTimeZoneById("America/Chicago")
              let local = DateTime(2025, 11, 9, 7, 0, 0)
              let details = mkDetails "123" " Field " " Sub " local " Home " " Away "

              let expectedUtc =
                  TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), tz)

              let expected: Dedupe.Canon =
                  { ID = Some "123"
                    Date = DateTimeOffset expectedUtc
                    Home = "Home"
                    Away = "Away"
                    Venue = Some "Field"
                    SubVenue = Some "Sub" }

              let actual = Dedupe.canon tz details
              Expect.equal actual expected "canon record should match expected values") ]

let private matchTests =
    testList
        "Dedupe.matches"
        [ testCase "matches when IDs align" (fun _ ->
              let tz = TimeZoneInfo.Utc
              let details = mkDetails "ABC" "Field" "1" (DateTime.UtcNow) "A" "B"
              let canon = Dedupe.canon tz details

              let existing = mkExisting "ABC" DateTimeOffset.Now "X" "Y" "Z" "W"

              Expect.isTrue (Dedupe.matches canon existing) "ID match should succeed")
          testCase "matches on fields when ID missing" (fun _ ->
              let tz = TimeZoneInfo.Utc
              let local = DateTime(2025, 11, 9, 7, 0, 0)
              let details = mkDetails "" "Field" "Sub" local "Home Team" "Away Team"
              let canon = Dedupe.canon tz details

              let utc = Dedupe.canon tz details |> fun c -> c.Date

              let existing =
                  mkExisting
                      ""
                      utc
                      "home team"
                      "away team"
                      "field"
                      "sub"

              Expect.isTrue (Dedupe.matches canon existing) "field comparison should be case-insensitive")
          testCase "matches when venue empty in existing" (fun _ ->
              let tz = TimeZoneInfo.Utc
              let local = DateTime(2025, 11, 9, 7, 0, 0)
              let details = mkDetails "" "Field" "" local "Home" "Away"
              let canon = Dedupe.canon tz details

              let existing = mkExisting "" canon.Date "Home" "Away" "" ""

              Expect.isTrue (Dedupe.matches canon existing) "empty existing venue should default to match")
          testCase "mismatched venue causes false" (fun _ ->
              let tz = TimeZoneInfo.Utc
              let details = mkDetails "" "Field" "Sub" DateTime.UtcNow "Home" "Away"
              let canon = Dedupe.canon tz details

              let existing = mkExisting "" canon.Date "Home" "Away" "Different" "Sub"

              Expect.isFalse (Dedupe.matches canon existing) "different venue should fail") ]

[<Tests>]
let tests = testList "Dedupe" [ canonTests; matchTests ]
