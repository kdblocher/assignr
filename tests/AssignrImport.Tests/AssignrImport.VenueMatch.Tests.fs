module AssignrImport.Tests.VenueMatchTests

open Expecto
open AssignrImport
open AssignrImport.VenueMatch

let private venues = [ (1, "Main Park"); (2, "Downtown Field") ]
let private resolver = VenueMatch.mkResolver venues 0.5

let private venueTests =
    testList
        "VenueMatch"
        [ testCase "exact match returns canonical name" (fun _ ->
              Expect.equal (resolver "main park") (Some "Main Park") "exact match is case-insensitive")
          testCase "fuzzy match within threshold" (fun _ ->
              let fuzzy = VenueMatch.mkResolver venues 0.4
              Expect.equal (fuzzy "downtown feild") (Some "Downtown Field") "fuzzy match")
          testCase "below threshold returns none" (fun _ ->
              let strict = VenueMatch.mkResolver venues 0.9
              Expect.equal (strict "park") None "insufficient similarity") ]

[<Tests>]
let tests = venueTests
