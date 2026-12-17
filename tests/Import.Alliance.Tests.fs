module AssignrImport.Tests.ImportAllianceTests

open System
open System.IO
open Expecto
open AssignrImport.Core
open AssignrImport.Import

let private withTempFile fileName (content: string) f =
    let dir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())
    Directory.CreateDirectory dir |> ignore
    let path = Path.Combine(dir, fileName)
    File.WriteAllText(path, content)

    try
        f path
    finally
        if Directory.Exists dir then
            Directory.Delete(dir, true)

let private sheet =
    [ ",,,,,,,,,,,,,,,,,,,"
      "\"Saturday, Aug 29th\",,,,,,,,,,,,,,,,,,,"
      ",,,,,,,Referee Payment,,,Total,Midstate,IFC,,,,,,,"
      "Games:,,,Time:,Rantoul Field #:,Game Duration:,,C,AR1,AR2,\"$5,630\",$715,\"$1,885\",,,,,,,"
      "4v4,,,,,,,,,,,,,,,,,,,"
      "IFC U8 Girls Orange,vs,CIS U8,3:30 PM,16A,2 x 20,,no refs,,,,,,,,,,,,"
      "7v7,,,,,,,,,,,,,,,,,,,"
      "IFC U9 Boys Blue,vs,Midstate U9 Boys,11:00 AM,9A,2 x 25,,$35,,,$35,$17.50,$17.50,,,,,,,"
      "9v9,,,,,,,,,,,,,,,,,,,"
      "Midstate U12 Boys,vs,VC Academy U12 B,10:00 AM,15B,2 x 25,,,$45,$45,$90,$45.00,,,,,,,,"
      "11v11,,,,,,,,,,,,,,,,,,,"
      "MSSC Jr High,vs,Limestone U13 Boys,1:45 PM,12,2 x 30,,$55,$40,$40,$135,,,,,,,,,"
      ",,,,,,,,,,,,,,,,,,," ]
    |> String.concat "\n"

let private runImport fileName content =
    withTempFile fileName content (fun path -> Alliance.read path None)

let private defaultFileName =
    "Alliance Friendlies - 8_29 - Saturday August 29th, 2026 - Rantoul.csv"

let private importTests =
    testList
        "Import.Alliance.read"
        [ testCase "parses game rows and skips 'no refs' games" (fun _ ->
              let games = runImport defaultFileName sheet
              Expect.equal games.Length 3 "4v4 'no refs' game is skipped"

              let g = games.Head
              Expect.equal g.Details.Home "IFC U9 Boys Blue" "home"
              Expect.equal g.Details.Away "Midstate U9 Boys" "away"
              Expect.equal g.Details.Date (DateTime(2026, 8, 29, 11, 0, 0)) "sheet date + row time"
              Expect.equal g.Details.Venue "Rantoul" "venue from 'Field #:' header"
              Expect.equal g.Details.SubVenue "9A" "field"
              Expect.equal g.Details.Gender Gender.Boys "gender from team names"
              Expect.equal g.Details.Notes "7v7 | 2 x 25" "section and duration in notes"
              Expect.equal g.AgeSequence [ AgeGroup.Other "U9" ] "age from team name")
          testCase "derives crew slots from the fee columns" (fun _ ->
              let games = runImport defaultFileName sheet

              Expect.equal
                  (games |> List.map (fun g -> g.Officials))
                  [ [ Role.Referee, "" ]
                    [ Role.AssistantReferee, ""; Role.AssistantReferee, "" ]
                    [ Role.Referee, ""; Role.AssistantReferee, ""; Role.AssistantReferee, "" ] ]
                  "7v7 solo, 9v9 dual, 11v11 triple")
          testCase "takes the year from the file name when the sheet omits it" (fun _ ->
              let games = runImport "friendlies 2027.csv" sheet
              Expect.equal games.Head.Details.Date.Year 2027 "file-name year")
          testCase "falls back to the section label when no team has an age" (fun _ ->
              let games = runImport defaultFileName sheet
              let jrHigh = games |> List.find (fun g -> g.Details.Home = "MSSC Jr High")
              Expect.equal jrHigh.AgeSequence [ AgeGroup.Other "U13" ] "away team age wins"

              let noAge =
                  sheet.Replace("MSSC Jr High,vs,Limestone U13 Boys", "MSSC Jr High,vs,Limestone 13/14")
                  |> runImport defaultFileName

              let g = noAge |> List.find (fun g -> g.Details.Home = "MSSC Jr High")
              Expect.equal g.AgeSequence [ AgeGroup.Other "11v11" ] "section label fallback") ]

[<Tests>]
let tests = importTests
