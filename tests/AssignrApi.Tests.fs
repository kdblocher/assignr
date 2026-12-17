module AssignrImport.Tests.AssignrApiTests

open System
open Expecto
open AssignrImport.Core
open AssignrImport.Api

let private soccerPlanetGame =
    { Details =
        { ID = "82229"
          Venue = "Soccer Planet"
          SubVenue = "Indoor Field 1"
          Date = DateTime(2026, 12, 16, 19, 0, 0)
          Gender = Coed
          Home = "Dad City"
          Away = "Spain"
          Notes = "Over 30" }
      AgeGroup = Other "Indoor - Adult"
      Pattern = Solo "" }

[<Tests>]
let tests =
    testList
        "AssignrApi.createGamePayload"
        [ test "sends the game's pattern as pattern_name" {
              let payload = Assignr.createGamePayload "Soccer Planet" false soccerPlanetGame
              Expect.equal payload.pattern_name "Solo" "Solo pattern"
          }

          test "sends gender, sub-venue, game ID and note" {
              let payload = Assignr.createGamePayload "Soccer Planet" false soccerPlanetGame
              Expect.equal payload.gender_name "Coed" "gender"
              Expect.equal payload.subvenue "Indoor Field 1" "sub-venue"
              Expect.equal payload.user_defined_id "82229" "game ID"
              Expect.equal payload.public_note_text "Over 30" "note"
          }

          test "sends is_public from the publish option" {
              let published = Assignr.createGamePayload "Soccer Planet" true soccerPlanetGame
              let unpublished = Assignr.createGamePayload "Soccer Planet" false soccerPlanetGame
              Expect.equal published.is_public "true" "publish on"
              Expect.equal unpublished.is_public "false" "publish off"
          } ]
