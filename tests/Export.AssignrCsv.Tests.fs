module AssignrImport.Tests.ExportAssignrCsvTests

open System
open System.IO
open Expecto
open AssignrImport
open AssignrImport.Core
open AssignrImport.Export
open AssignrImport.Cli
open AssignrImport.Ports
open AssignrImport.Util

let private withTempFile (f: string -> 'a) : 'a =
    let path = Path.GetTempFileName()

    try
        f path
    finally
        if File.Exists path then
            File.Delete path

let private mkCli dedup csvPath venueOpt =
    { siteId = "1"
      league = "Premier"
      venue = venueOpt
      tzId = "America/Chicago"
      dryRun = true
      publish = false
      assignments = AssignMode.AssignAll
      includeUnassigned = true
      dedup = dedup
      canonicalizeVenues = false
      myName = None
      clientId = "client"
      clientSecret = "secret"
      importKind = ImportKind.GotSport
      importPath = ""
      exportKind = ExportKind.AssignrCsvExport
      csvOutput = Some csvPath }

let private mkInstance id venue notes pattern =
    { Details =
        { ID = id
          Venue = venue
          SubVenue = "Field 1"
          Date = DateTime(2025, 11, 9, 19, 0, 0)
          Gender = Gender.Boys
          Home = "Home"
          Away = "Away"
          Notes = notes }
      AgeGroup = AgeGroup.Other "U12"
      Pattern = pattern }

let private mkPlanned inst existing =
    { Instance = inst; Existing = existing }

let private readCsv path = File.ReadAllLines(path) |> Array.toList

let private exporterTests =
    testList
        "Export.AssignrCsv"
        [ testCase "writes csv honoring venue override" (fun _ ->
              withTempFile (fun csvPath ->
                  let cli = mkCli false csvPath (Some "Override Venue")
                  let inst = mkInstance "ID1" "Original" "Note" (Pattern.Triple("R", "A1", "A2"))
                  let exporter = AssignrCsv.mkCsvExporter cli
                  exporter.Execute [ mkPlanned inst None ]

                  let lines = readCsv csvPath
                  Expect.equal lines.Length 2 "header + row"

                  let header = lines.Head.Split(',') |> Array.toList
                  Expect.contains header "Venue" "venue header"

                  let row = lines.[1].Split(',') |> Array.toList
                  let venueIndex = header |> List.findIndex ((=) "Venue")
                  Expect.equal row.[venueIndex] "Override Venue" "venue overridden"))
          testCase "dedup skips rows with existing" (fun _ ->
              withTempFile (fun csvPath ->
                  let cli = mkCli true csvPath None
                  let inst1 = mkInstance "dup" "Main" "" (Pattern.Triple("", "", ""))
                  let inst2 = mkInstance "new" "Main" "" (Pattern.Triple("", "", ""))

                  let planned =
                      [ mkPlanned
                            inst1
                            (Some
                                { Id = "dup"
                                  Date = DateTimeOffset.Now
                                  Home = "H"
                                  Away = "A"
                                  Venue = ""
                                  SubVenue = ""
                                  AgeGroup = "" })
                        mkPlanned inst2 None ]

                  AssignrCsv.mkCsvExporter cli |> fun e -> e.Execute planned

                  let rows = readCsv csvPath
                  Expect.equal rows.Length 2 "only header + one row"
                  Expect.isTrue (rows.[1].Contains "new") "only non-duplicate exported"))
          testCase "when no rows only required headers are emitted" (fun _ ->
              withTempFile (fun csvPath ->
                  let cli = mkCli false csvPath None
                  AssignrCsv.mkCsvExporter cli |> fun e -> e.Execute []
                  let header = readCsv csvPath |> List.head
                  let cols = header.Split(',') |> Array.toList

                  Expect.equal
                      (Set.ofList cols)
                      (set
                          [ "Date"
                            "Time"
                            "Venue"
                            "Age Group"
                            "Home Team"
                            "Away Team"
                            "League"
                            "Pattern" ])
                      "required headers only"))
          testCase "escapes commas and quotes in fields" (fun _ ->
              withTempFile (fun csvPath ->
                  let cli = mkCli false csvPath None
                  let inst =
                      mkInstance "ID,2" "Venue" "He said \"\"hi\"\"" (Pattern.Triple("R,1", "A\"\"1", "A2"))
                  AssignrCsv.mkCsvExporter cli |> fun e -> e.Execute [ mkPlanned inst None ]
                  let lines = readCsv csvPath
                  let header = lines.Head.Split(',') |> Array.toList
                  let data = parseCsvLine lines.[1]
                  let col name = data.[header |> List.findIndex ((=) name)]
                  Expect.equal (col "Notes") "He said \"\"hi\"\"" "notes preserved"
                  Expect.equal (col "Assigned Official 1") "R,1" "comma retained"
                  Expect.equal (col "Assigned Official 2") "A\"\"1" "quotes retained"))
          testCase "keeps optional columns when non-empty" (fun _ ->
              withTempFile (fun csvPath ->
                  let cli = mkCli false csvPath None
                  let inst1 = mkInstance "id1" "Main" "" (Pattern.Triple("a", "b", "c"))
                  let inst2 = mkInstance "id2" "Main" "" (Pattern.Solo "solo")

                  AssignrCsv.mkCsvExporter cli
                  |> fun e -> e.Execute [ mkPlanned inst1 None; mkPlanned inst2 None ]

                  let lines = readCsv csvPath
                  Expect.equal lines.Length 3 "two rows"
                  let header = lines.Head.Split(',') |> Array.toList
                  Expect.isTrue (header |> List.contains "Assigned Official 3") "column kept"
                  let rowCells = parseCsvLine lines.[2]
                  let col name = rowCells.[header |> List.findIndex ((=) name)]
                  Expect.equal (col "Assigned Official 1") "solo" "solo official present"
                  Expect.equal (col "Assigned Official 3") "" "empty column still emitted"))
          testCase "dedup false emits all rows" (fun _ ->
              withTempFile (fun csvPath ->
                  let cli = mkCli false csvPath None
                  let inst1 = mkInstance "id1" "Main" "" (Pattern.Triple("", "", ""))
                  let inst2 = mkInstance "id2" "Main" "" (Pattern.Triple("", "", ""))
                  let exporter = AssignrCsv.mkCsvExporter cli

                  exporter.Execute
                      [ mkPlanned
                            inst1
                            (Some
                                { Id = "dup"
                                  Date = DateTimeOffset.Now
                                  Home = "H"
                                  Away = "A"
                                  Venue = ""
                                  SubVenue = ""
                                  AgeGroup = "" })
                        mkPlanned inst2 None ]

                  let lines = readCsv csvPath
                  Expect.equal lines.Length 3 "dup not skipped when dedup=false"
                  let header = lines.Head.Split(',') |> Array.toList
                  let ids =
                      lines.Tail
                      |> List.map (fun row ->
                          let cells = parseCsvLine row
                          cells.[header |> List.findIndex ((=) "Game ID")])
                  Expect.equal ids [ "id1"; "id2" ] "all rows kept")) ]

[<Tests>]
let tests = exporterTests
