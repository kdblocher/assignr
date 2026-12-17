module AssignrImport.Tests.ImportArbiterTests

open System
open System.IO
open Expecto
open AssignrImport
open AssignrImport.Core
open AssignrImport.Import

let private withTempFile (content: string) f =
    let path = Path.GetTempFileName()
    File.WriteAllText(path, content)
    try
        f path
    finally
        if File.Exists path then
            File.Delete path

let private header =
    "Game,Date & Time,Sport & Level,Site,Home,Away,Extra"

let private sampleGameRow =
    " 1234A ,11/09/2025 7:00 PM,Boys HS SoccerVarsity/JV,Main Field,Home FC,Away SC,foo"

let private officialRows =
    [ "Referee,John_Doe"
      "AR,Ann Ar1"
      "Assistant Referee,Alex Ar2" ]

let private runImport lines =
    lines
    |> String.concat "\n"
    |> fun csv -> withTempFile csv (fun path -> Arbiter.read path None)

let private arbiterTests =
    testList
        "Import.Arbiter.read"
        [ testCase "parses game with officials and multi-level ages" (fun _ ->
              let games = runImport (header :: sampleGameRow :: officialRows)

              let dt = DateTime(2025, 11, 9, 19, 0, 0)

              let expected: GameInput =
                  { Details =
                      { ID = "1234"
                        Venue = "Main Field"
                        SubVenue = ""
                        Date = dt
                        Gender = Gender.Boys
                        Home = "Home FC"
                        Away = "Away SC"
                        Notes = "" }
                    AgeSequence = [ AgeGroup.Varsity; AgeGroup.JV ]
                    Officials =
                      [ Role.Referee, "John_Doe"
                        Role.AssistantReferee, "Ann Ar1"
                        Role.AssistantReferee, "Alex Ar2" ] }

              Expect.equal games [ expected ] "parsed game matches expected")
          testCase "skips header rows mid stream" (fun _ ->
              let csvLines = [ header; sampleGameRow; header; sampleGameRow ]
              let games = runImport csvLines
              Expect.equal (games |> List.length) 2 "two games parsed"
              Expect.equal (games |> List.map (fun g -> g.Details.ID)) [ "1234"; "1234" ] "ids preserved")
          testCase "ignores official rows before any game" (fun _ ->
              let lines = officialRows @ [ header; sampleGameRow ]
              let games = runImport lines
              Expect.equal (games.Head.Officials |> List.length) 0 "no officials carried over" )
          testCase "invalid datetime rows are ignored" (fun _ ->
              let badRow = "99,Bad Date,Boys HS SoccerVarsity,Main,Team A,Team B,"
              let lines = [ header; badRow; sampleGameRow ]
              let games = runImport lines
              Expect.equal (games |> List.map (fun g -> g.Details.ID)) [ "1234" ] "only valid rows kept") ]

[<Tests>]
let tests = arbiterTests
