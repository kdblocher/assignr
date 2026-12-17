module AssignrImport.Tests.TransformGotSportTests

open System
open Expecto
open AssignrImport
open AssignrImport.Core
open AssignrImport.Transform
open AssignrImport.Cli
open AssignrImport.Ports

let private mkCli assignments myName =
    { siteId = "1"
      league = "League"
      venue = None
      tzId = "America/Chicago"
      dryRun = true
      publish = false
      assignments = assignments
      includeUnassigned = true
      dedup = true
      canonicalizeVenues = false
      myName = myName
      clientId = "client"
      clientSecret = "secret"
      importKind = ImportKind.GotSport
      importPath = "gotsport.csv"
      exportKind = ExportKind.AssignrCsvExport
      csvOutput = None }

let private mkGame age officials =
    { Details =
        { ID = "GS1"
          Venue = "Complex"
          SubVenue = "Field 3"
          Date = DateTime(2025, 11, 9, 12, 0, 0)
          Gender = Gender.Boys
          Home = "Alpha"
          Away = "Beta"
          Notes = "" }
      AgeSequence = [ age ]
      Officials = officials }

let private gotSportTests =
    testList
        "Transform.GotSport.expand"
        [ testCase "fills pattern from officials" (fun _ ->
              let officials =
                  [ Role.Referee, "Center"; Role.AssistantReferee, "AR1"; Role.AssistantReferee, "AR2" ]
              let inst = Transform.GotSport.expand (mkCli AssignMode.AssignAll None) (mkGame (AgeGroup.Other "U15") officials) |> List.head
              Expect.equal inst.Pattern (Pattern.Triple("Center", "AR1", "AR2")) "names propagated")
          testCase "defaults to solo for U8 when no officials" (fun _ ->
              let inst = Transform.GotSport.expand (mkCli AssignMode.AssignAll None) (mkGame (AgeGroup.Other "U8G") []) |> List.head
              Expect.equal inst.Pattern (Pattern.Solo "") "solo default")
          testCase "defaults to dual for U9 when no officials" (fun _ ->
              let inst = Transform.GotSport.expand (mkCli AssignMode.AssignAll None) (mkGame (AgeGroup.Other "U9G") []) |> List.head
              Expect.equal inst.Pattern (Pattern.Dual("", "")) "dual default")
          testCase "assignment me keeps only requested name" (fun _ ->
              let officials = [ Role.Referee, "Casey"; Role.AssistantReferee, "Blair" ]
              let cli = mkCli AssignMode.AssignMe (Some "Blair")
              let inst = Transform.GotSport.expand cli (mkGame (AgeGroup.Other "U12") officials) |> List.head
              Expect.equal inst.Pattern (Pattern.Dual("", "Blair")) "only Blair kept") ]

[<Tests>]
let tests = gotSportTests
