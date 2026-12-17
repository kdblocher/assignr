module AssignrImport.Tests.ImportGotSportTests

open System
open System.IO
open Expecto
open AssignrImport
open AssignrImport.Core
open AssignrImport.Import

let private withTempFile (content: string) f =
    let path = Path.GetTempFileName()
    File.WriteAllText(path, content)
    try f path
    finally if File.Exists path then File.Delete path

let private header =
    "Match #,Date,Start Time,Venue,Field,Home Team,Away Team,Division,Gender,Notes,Referee,Asst Referee 1,Asst Referee 2"

let private row =
    "99,11/09/2025,19:15,Main Park,Field 7,Alpha,Beta,U15 Boys,Coed,Bring pinnies,Ref Name,AR One,AR Two"

let private mkExpected () =
    { Details =
        { ID = "99"
          Date = DateTime(2025, 11, 9, 19, 15, 0)
          Venue = "Main Park"
          SubVenue = "7"
          Home = "Alpha"
          Away = "Beta"
          Gender = Gender.Coed
          Notes = "Bring pinnies" }
      AgeSequence = [ AgeGroup.Other "U15" ]
      Officials =
        [ Role.Referee, "Ref Name"
          Role.AssistantReferee, "AR One"
          Role.AssistantReferee, "AR Two" ] }

let private runImport lines =
    lines |> String.concat "\n" |> fun csv -> withTempFile csv (fun path -> GotSport.read path None)

let private importTests =
    testList
        "Import.GotSport.read"
        [ testCase "parses a fully populated row" (fun _ ->
              let games = runImport [ header; row ]
              Expect.equal games [ mkExpected() ] "exact match")
          testCase "handles missing ID and description" (fun _ ->
              let rowNoId =
                  ",11/10/2025,09:00,Main Park,Field 3,Omega,Sigma,U12,Girls,,Ref,AR1,"
              let games = runImport [ header; rowNoId ]
              let g = games.Head
              Expect.equal g.Details.ID "" "blank id"
              Expect.equal g.Details.Notes "" "notes default"
              Expect.equal g.AgeSequence [ AgeGroup.Other "U12" ] "age parsed")
          testCase "ignores blank lines and invalid rows" (fun _ ->
              let bad = "abc,,--,," // cannot parse date/time
              let games = runImport [ header; bad; row; "" ]
              Expect.equal (games.Length) 1 "only valid rows remain")
          testCase "normalizes subvenue digits" (fun _ ->
              let rowField =
                  "12,11/11/2025,10:00,Complex,Pitch 12B,Home,Away,U14,Girls,,Ref,AR1,AR2"
              let games = runImport [ header; rowField ]
              Expect.equal games.Head.Details.SubVenue "12B" "field normalized")
          testCase "maps HS divisions to U19" (fun _ ->
              let hs = "33,9/18/2026,5:30 PM,Rantoul,Field 14,VC Academy,Illinois FC,HS Girls,f,,,,"
              let games = runImport [ header; hs ]
              Expect.equal games.Head.AgeSequence [ AgeGroup.Other "U19" ] "HS is U19")
          testCase "captures optional fourth official" (fun _ ->
              let hdr = header + ",4th Official"
              let rowWithFourth = row + ",Fourth"
              let games = runImport [ hdr; rowWithFourth ]
              Expect.contains
                  games.Head.Officials
                  (Role.AssistantReferee, "Fourth")
                  "fourth official" ) ]

[<Tests>]
let tests = importTests
