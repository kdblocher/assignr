module AssignrImport.Tests.TransformAllianceTests

open System
open Expecto
open AssignrImport.Cli
open AssignrImport.Core
open AssignrImport.Ports
open AssignrImport.Transform

let private cli: CliArgs =
    { siteId = "1"
      league = "Alliance"
      venue = None
      tzId = "America/Chicago"
      dryRun = true
      publish = false
      assignments = AssignMode.AssignNone
      includeUnassigned = true
      dedup = false
      canonicalizeVenues = false
      myName = None
      clientId = "id"
      clientSecret = "secret"
      importKind = ImportKind.Alliance
      importPath = "in.csv"
      exportKind = ExportKind.AssignrCsvExport
      csvOutput = None }

let private mkInput age officials =
    { Details =
        { ID = ""
          Date = DateTime(2026, 8, 29, 10, 0, 0)
          Venue = "Rantoul"
          SubVenue = "9A"
          Home = "Home"
          Away = "Away"
          Gender = Gender.Boys
          Notes = "7v7 | 2 x 25" }
      AgeSequence = [ age ]
      Officials = officials }

let private expandOne input =
    (Alliance.expand cli input).Head

let private transformTests =
    testList
        "Transform.Alliance.expand"
        [ testCase "official count decides the pattern" (fun _ ->
              let solo = expandOne (mkInput (AgeGroup.Other "U9") [ Role.Referee, "" ])

              let dual =
                  expandOne (mkInput (AgeGroup.Other "U12") [ Role.AssistantReferee, ""; Role.AssistantReferee, "" ])

              let triple =
                  expandOne (
                      mkInput
                          (AgeGroup.Other "U13")
                          [ Role.Referee, ""; Role.AssistantReferee, ""; Role.AssistantReferee, "" ]
                  )

              Expect.equal solo.Pattern (Pattern.Solo "") "solo"
              Expect.equal dual.Pattern (Pattern.Dual("", "")) "dual"
              Expect.equal triple.Pattern (Pattern.Triple("", "", "")) "triple")
          testCase "falls back to age when no fee slots were found" (fun _ ->
              Expect.equal (expandOne (mkInput (AgeGroup.Other "U9") [])).Pattern (Pattern.Solo "") "U9 solo"
              Expect.equal (expandOne (mkInput (AgeGroup.Other "U11") [])).Pattern (Pattern.Dual("", "")) "U11 dual"

              Expect.equal
                  (expandOne (mkInput (AgeGroup.Other "U15") [])).Pattern
                  (Pattern.Triple("", "", ""))
                  "U15 triple"

              Expect.equal
                  (expandOne (mkInput (AgeGroup.Other "11v11") [])).Pattern
                  (Pattern.Triple("", "", ""))
                  "unparsable age defaults to triple")
          testCase "keeps details and age group" (fun _ ->
              let input = mkInput (AgeGroup.Other "U9") [ Role.Referee, "" ]
              let inst = expandOne input
              Expect.equal inst.Details input.Details "details preserved"
              Expect.equal inst.AgeGroup (AgeGroup.Other "U9") "age group") ]

[<Tests>]
let tests = transformTests
