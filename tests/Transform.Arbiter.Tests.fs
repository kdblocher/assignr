module AssignrImport.Tests.TransformArbiterTests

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
      importKind = ImportKind.Arbiter
      importPath = "arbiter.csv"
      exportKind = ExportKind.AssignrCsvExport
      csvOutput = None }

let private sampleGame ages officials =
    { Details =
        { ID = "GAME1"
          Venue = "Stadium"
          SubVenue = ""
          Date = DateTime(2025, 11, 9, 19, 0, 0)
          Gender = Gender.Boys
          Home = "Home"
          Away = "Away"
          Notes = "" }
      AgeSequence = ages
      Officials = officials }

let private arbiterTests =
    testList
        "Transform.Arbiter.expand"
        [ testCase "splits double-header and offsets time" (fun _ ->
              let officials =
                  [ Role.Referee, "Referee"
                    Role.AssistantReferee, "AR1"
                    Role.AssistantReferee, "AR2" ]

              let game = sampleGame [ AgeGroup.Varsity; AgeGroup.JV ] officials
              let instances = Transform.Arbiter.expand (mkCli AssignMode.AssignAll None) game

              Expect.equal instances.Length 2 "two instances"

              let first = instances.[0]
              let second = instances.[1]

              Expect.equal first.Details.ID "GAME1" "varsity id"
              Expect.equal second.Details.ID "GAME1-JV" "jv suffix"
              Expect.equal second.Details.Date (first.Details.Date.AddMinutes(120.0)) "JV kickoff"
              Expect.equal first.Pattern (Pattern.Triple("Referee", "AR1", "AR2")) "varsity triple"
              Expect.equal second.Pattern (Pattern.Dual("AR1", "AR2")) "jv dual")
          testCase "assignment none blanks names" (fun _ ->
              let officials = [ Role.Referee, "Center"; Role.AssistantReferee, "Wing" ]
              let cli = mkCli AssignMode.AssignNone None
              let inst = Transform.Arbiter.expand cli (sampleGame [ AgeGroup.Varsity ] officials) |> List.head
              Expect.equal inst.Pattern (Pattern.Dual("", "")) "all blank"
              Expect.equal inst.Details.ID "GAME1" "id unchanged")
          testCase "assignment me keeps only my slot" (fun _ ->
              let officials =
                  [ Role.Referee, "Remy"; Role.AssistantReferee, "alex"; Role.AssistantReferee, "Blake" ]

              let cli = mkCli AssignMode.AssignMe (Some "Alex")
              let inst = Transform.Arbiter.expand cli (sampleGame [ AgeGroup.Varsity ] officials) |> List.head

              Expect.equal inst.Pattern (Pattern.Triple("", "alex", "")) "only alex kept")
          testCase "two unique officials yield dual for both ages" (fun _ ->
              let officials = [ Role.Referee, "Remy"; Role.AssistantReferee, "Casey" ]
              let cli = mkCli AssignMode.AssignAll None
              let instances = Transform.Arbiter.expand cli (sampleGame [ AgeGroup.Varsity; AgeGroup.JV ] officials)
              instances |> List.iter (fun inst -> Expect.equal inst.Pattern (Pattern.Dual("Remy", "Casey")) "dual pattern" ) ) ]

[<Tests>]
let tests = arbiterTests
