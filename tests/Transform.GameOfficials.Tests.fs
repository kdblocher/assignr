module AssignrImport.Tests.TransformGameOfficialsTests

open System
open Expecto
open AssignrImport
open AssignrImport.Core
open AssignrImport.Transform
open AssignrImport.Cli
open AssignrImport.Ports

let private mkCli =
    { siteId = "1"
      league = "League"
      venue = None
      tzId = "America/Chicago"
      dryRun = true
      publish = false
      assignments = AssignMode.AssignAll
      includeUnassigned = true
      dedup = true
      canonicalizeVenues = false
      myName = None
      clientId = "client"
      clientSecret = "secret"
      importKind = ImportKind.GameOfficials
      importPath = "gameofficials.csv"
      exportKind = ExportKind.AssignrCsvExport
      csvOutput = None }

let private sampleDetails venue notes =
    { ID = "GF1"
      Venue = venue
      SubVenue = ""
      Date = DateTime(2025, 11, 9, 18, 0, 0)
      Gender = Gender.Girls
      Home = "Home"
      Away = "Away"
      Notes = notes }

let private mkGame venue notes age =
    { Details = sampleDetails venue notes
      AgeSequence = [ age ]
      Officials = [] }

let private gameOfficialsTests =
    testList
        "Transform.GameOfficials.expand"
        [ testCase "non Soccer Planet keeps original info" (fun _ ->
              let inst = Transform.GameOfficials.expand mkCli (mkGame "Community Field" "" (AgeGroup.Other "U12")) |> List.head
              Expect.equal inst.AgeGroup (AgeGroup.Other "U12") "age preserved"
              Expect.equal inst.Details.Notes "" "notes unchanged"
              Expect.equal inst.Pattern (Pattern.Triple("", "", "")) "triple default")
          testCase "Soccer Planet youth becomes indoor bucket" (fun _ ->
              let inst =
                  Transform.GameOfficials.expand mkCli (mkGame "Soccer Planet Court" "Reminder" (AgeGroup.Other "U12"))
                  |> List.head

              Expect.equal inst.AgeGroup (AgeGroup.Other "Indoor - Youth") "youth bucket"
              Expect.equal inst.Details.Notes "Reminder | U12" "notes merged"
              Expect.equal inst.Pattern (Pattern.Solo "") "solo pattern")
          testCase "Soccer Planet adult flagged as indoor adult" (fun _ ->
              let inst =
                  Transform.GameOfficials.expand mkCli (mkGame "Soccer Planet" "" AgeGroup.Over30)
                  |> List.head

              Expect.equal inst.AgeGroup (AgeGroup.Other "Indoor - Adult") "adult bucket"
              Expect.equal inst.Details.Notes "Over 30" "adult note") ]

[<Tests>]
let tests = gameOfficialsTests
