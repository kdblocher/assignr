module AssignrImport.Tests.ImportGameOfficialsTests

open System
open System.IO
open Expecto
open AssignrImport
open AssignrImport.Core
open AssignrImport.Import

let private withTempFile (content: string) (f: string -> 'a) =
    let path = Path.GetTempFileName()
    File.WriteAllText(path, content)
    try
        f path
    finally
        if File.Exists path then
            File.Delete path

let private sampleHeader =
    "Game Number,Game Date,Game Time,Age,Level,Gender,Location,Resource,SubResource,Home,Away,Description"

let private sampleRow =
    "42,11/09/2025,7:00 PM,U12,,Boys,Soccer Planet,Field 1,,Home FC,Away SC,Important match"

let private sampleRowNoDesc =
    "43,11/10/2025,7:30 PM,U10,,Girls,City Park,Field 2,,Alpha FC,Beta SC,"

let private mkGameTests =
    testList
        "Import.GameOfficials.read"
        [ testCase "parses a single data row" (fun _ ->
              let csv = String.concat "\n" [ sampleHeader; sampleRow ]

              let games =
                  withTempFile csv (fun path -> GameOfficials.read path None)

              let expectedDate = DateTime(2025, 11, 9, 19, 0, 0)

              let expected: GameInput =
                  { Details =
                      { ID = "42"
                        Venue = "Soccer Planet"
                        SubVenue = "Field 1"
                        Date = expectedDate
                        Gender = Gender.Boys
                        Home = "Home FC"
                        Away = "Away SC"
                        Notes = "Important match" }
                    AgeSequence = [ AgeGroup.Other "U12" ]
                    Officials = [] }

              Expect.equal games [ expected ] "one game with expected shape")
          testCase "skips invalid rows" (fun _ ->
              let rowInvalidDate =
                  "99,invalid,7:00 PM,U10,,Girls,Soccer Planet,Field 2,,Home,Away,"

              let csv = String.concat "\n" [ sampleHeader; rowInvalidDate; sampleRow ]

              let games =
                  withTempFile csv (fun path -> GameOfficials.read path None)

              Expect.equal (List.length games) 1 "only valid rows kept"
              Expect.equal games.Head.Details.ID "42" "valid row preserved")
          testCase "handles missing description" (fun _ ->
              let csv = String.concat "\n" [ sampleHeader; sampleRowNoDesc ]
              let games = withTempFile csv (fun path -> GameOfficials.read path None)
              Expect.equal games.Head.Details.Notes "" "notes default"
              Expect.equal games.Head.Details.ID "43" "id parsed")
          testCase "ignores repeated header rows" (fun _ ->
              let csv = String.concat "\n" [ sampleHeader; sampleRow; sampleHeader; sampleRowNoDesc ]
              let games = withTempFile csv (fun path -> GameOfficials.read path None)
              Expect.equal (games |> List.map (fun g -> g.Details.ID)) [ "42"; "43" ] "order preserved")
          testCase "treats lettered division levels as tiers, not genders" (fun _ ->
              let rowB = "44,11/16/2026,07:00pm,Adult,B - Intermediate,Coed,Soccer Planet,Indoor Field 1,,Home,Away,-"
              let csv = String.concat "\n" [ sampleHeader; rowB ]
              let games = withTempFile csv (fun path -> GameOfficials.read path None)
              Expect.equal games.Head.Details.Gender Gender.Coed "B tier stays coed")
          testCase "level can still narrow coed to a gender" (fun _ ->
              let rowMen = "45,11/16/2026,07:00pm,Adult,Men's Open,Coed,Soccer Planet,Indoor Field 1,,Home,Away,-"
              let csv = String.concat "\n" [ sampleHeader; rowMen ]
              let games = withTempFile csv (fun path -> GameOfficials.read path None)
              Expect.equal games.Head.Details.Gender Gender.Boys "men's level is boys")
          testCase "ignores extra columns" (fun _ ->
              let rowExtra = sampleRow + ",Extra"
              let csv = String.concat "\n" [ sampleHeader; rowExtra ]
              let games = withTempFile csv (fun path -> GameOfficials.read path None)
              Expect.equal (games.Head.Details.ID) "42" "still parsed") ]

[<Tests>]
let tests = mkGameTests
