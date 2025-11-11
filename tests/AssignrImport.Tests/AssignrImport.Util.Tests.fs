module AssignrImport.Tests.UtilTests

open System
open System.Text.Json
open Expecto
open AssignrImport.Util

let private parseCsvTests =
    testList
        "parseCsvLine"
        [ for (name, input, expected) in
              [ "null input", null, []
                "empty string", "", [ "" ]
                "single field", "single", [ "single" ]
                "simple commas", "alpha,bravo", [ "alpha"; "bravo" ]
                "trimmed fields", "  alpha  ,  bravo ", [ "alpha"; "bravo" ]
                "trailing empty", "alpha,bravo,", [ "alpha"; "bravo"; "" ]
                "quoted field", "\"quoted\"", [ "quoted" ]
                "quoted newline", "\"line\nbreak\",beta", [ "line\nbreak"; "beta" ]
                "mixed quotes",
                "alpha,\"bravo, charlie\",\"he said \"\"hi\"\"\",delta",
                [ "alpha"; "bravo, charlie"; "he said \"hi\""; "delta" ] ] do
              testCase name (fun _ ->
                  let actual = parseCsvLine input
                  Expect.equal actual expected name) ]

let private stripTests =
    testList
        "stripParenDay"
        [ for (name, input, expected) in
              [ "suffix day", "Nov 9 (Sun) 2025", "Nov 9 2025"
                "prefix day", "(Mon) Nov 10 2025", "Nov 10 2025"
                "no parens", "No parens", "No parens" ] do
              testCase name (fun _ ->
                  let actual = stripParenDay input
                  Expect.equal actual expected name) ]

let private parseLocalTests =
    testList
        "tryParseLocal"
        [ for (name, input, expected) in
              [ "mdy time", "11/09/2025 7:00 PM", DateTime(2025, 11, 9, 19, 0, 0)
                "iso date", "2025-11-09", DateTime(2025, 11, 9, 0, 0, 0)
                "24h", "12/05/2025 13:30", DateTime(2025, 12, 5, 13, 30, 0) ] do
              testCase ($"{name} success") (fun _ ->
                  let actual = tryParseLocal input
                  Expect.equal actual (Some expected) name)
          for (name, input) in [ "garbage", "invalid text"; "nonsense date", "32/32/2025"; "empty", "" ] do
              testCase ($"{name} failure") (fun _ ->
                  let actual = tryParseLocal input
                  Expect.equal actual None name) ]

let private trimTests =
    testList
        "trimOrEmpty"
        [ for (name, input, expected) in
              [ "null", null, ""
                "empty", "", ""
                "whitespace", "   ", ""
                "padded", "  alpha  ", "alpha" ] do
              testCase name (fun _ ->
                  let actual = trimOrEmpty input
                  Expect.equal actual expected name) ]

let private eqiTests =
    testList
        "eqi"
        [ for (name, a, b, expected) in
              [ "same", "Foo", "foo", true
                "trimmed", " Foo ", "foo", true
                "different", "foo", "bar", false
                "blank", "", null, true ] do
              testCase name (fun _ ->
                  let actual = eqi a b
                  Expect.equal actual expected name) ]

let private localizedDateTests =
    testList
        "localizedDate"
        [ for (name, input, expected) in
              [ "december", DateTime(2025, 12, 5), "Dec 5 2025"
                "january", DateTime(2024, 1, 1), "Jan 1 2024" ] do
              testCase name (fun _ ->
                  let actual = localizedDate input
                  Expect.equal actual expected name) ]

let private localizedTimeTests =
    testList
        "localizedTime"
        [ for (name, input, expected) in
              [ "afternoon", DateTime(2025, 12, 5, 13, 5, 0), "1:05 PM"
                "midnight", DateTime(2025, 12, 5, 0, 15, 0), "12:15 AM"
                "noon", DateTime(2025, 12, 5, 12, 0, 0), "12:00 PM" ] do
              testCase name (fun _ ->
                  let actual = localizedTime input
                  Expect.equal actual expected name) ]

let private tryPropTests =
    testList
        "tryProp"
        [ for (name, json, prop, expected) in
              [ "existing", """{"name":"Assignr","count":5}""", "name", Some "Assignr"
                "missing", """{"name":"Assignr"}""", "missing", None ] do
              testCase name (fun _ ->
                  let el = JsonDocument.Parse(json).RootElement
                  let actual = tryProp el prop |> Option.map (fun v -> v.GetString())
                  Expect.equal actual expected name) ]

let private findStrTests =
    testList
        "findStr"
        [ for (name, json, props, expected) in
              [ "first match", """{"title":"Hello","name":"World"}""", [ "missing"; "title"; "name" ], Some "Hello"
                "no strings", """{"value":5}""", [ "value"; "fallback" ], None ] do
              testCase name (fun _ ->
                  let el = JsonDocument.Parse(json).RootElement
                  let actual = findStr el props
                  Expect.equal actual expected name) ]

let private toUtcTests =
    testList
        "toUtc"
        [ for (name, tzId, local, expectedUtc) in
              [ "central",
                "America/Chicago",
                DateTime(2025, 11, 9, 7, 0, 0),
                DateTime(2025, 11, 9, 13, 0, 0, DateTimeKind.Utc)
                "eastern",
                "America/New_York",
                DateTime(2025, 11, 9, 7, 0, 0),
                DateTime(2025, 11, 9, 12, 0, 0, DateTimeKind.Utc) ] do
              testCase name (fun _ ->
                  let tz = TimeZoneInfo.FindSystemTimeZoneById(tzId)
                  let actual = toUtc tz local
                  Expect.equal actual.UtcDateTime expectedUtc name) ]

[<Tests>]
let tests =
    testList
        "Util"
        [ parseCsvTests
          stripTests
          parseLocalTests
          trimTests
          eqiTests
          localizedDateTests
          localizedTimeTests
          tryPropTests
          findStrTests
          toUtcTests ]
