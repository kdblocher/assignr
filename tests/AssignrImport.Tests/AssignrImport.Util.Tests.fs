module AssignrImport.Tests.UtilTests

open System
open System.Text.Json
open Xunit
open FsUnit.Xunit
open AssignrImport.Util
open AssignrImport.Tests


[<CLIMutable>]
type CsvCase = { Input: string; Expected: string list }

type CsvCaseData() =
    inherit
        TestCases<CsvCase>(
            [ { Input = null; Expected = [] }
              { Input = ""; Expected = [ "" ] }
              { Input = "single"; Expected = [ "single" ] }
              { Input = "alpha,bravo"; Expected = [ "alpha"; "bravo" ] }
              { Input = "  alpha  ,  bravo "; Expected = [ "alpha"; "bravo" ] }
              { Input = "alpha,bravo,"; Expected = [ "alpha"; "bravo"; "" ] }
              { Input = "\"quoted\""; Expected = [ "quoted" ] }
              { Input = "\"line\nbreak\",beta"; Expected = [ "line\nbreak"; "beta" ] }
              { Input = "alpha,\"bravo, charlie\",\"he said \"\"hi\"\"\",delta"
                Expected = [ "alpha"; "bravo, charlie"; "he said \"hi\""; "delta" ] } ] )

[<Theory>]
[<ClassData(typeof<CsvCaseData>)>]
let ``parseCsvLine handles mixed formats`` (caseData: CsvCase) =
    parseCsvLine caseData.Input |> should equal caseData.Expected

[<CLIMutable>]
type StripCase = { Input: string; Expected: string }

type StripCaseData() =
    inherit
        TestCases<StripCase>(
            [ { Input = "Nov 9 (Sun) 2025"; Expected = "Nov 9 2025" }
              { Input = "(Mon) Nov 10 2025"; Expected = "Nov 10 2025" }
              { Input = "No parens"; Expected = "No parens" } ] )

[<Theory>]
[<ClassData(typeof<StripCaseData>)>]
let ``stripParenDay removes embedded day names`` (caseData: StripCase) =
    stripParenDay caseData.Input |> should equal caseData.Expected

[<CLIMutable>]
type ParseLocalCase = { Input: string; Expected: DateTime option }

type ParseLocalSuccessData() =
    inherit
        TestCases<ParseLocalCase>(
            [ { Input = "11/09/2025 7:00 PM"
                Expected = Some(DateTime(2025, 11, 9, 19, 0, 0)) }
              { Input = "2025-11-09"
                Expected = Some(DateTime(2025, 11, 9, 0, 0, 0)) }
              { Input = "12/05/2025 13:30"
                Expected = Some(DateTime(2025, 12, 5, 13, 30, 0)) } ] )

type ParseLocalFailureData() =
    inherit
        TestCases<ParseLocalCase>(
            [ { Input = "invalid text"; Expected = None }
              { Input = "32/32/2025"; Expected = None }
              { Input = ""; Expected = None } ] )

[<Theory>]
[<ClassData(typeof<ParseLocalSuccessData>)>]
let ``tryParseLocal accepts multiple formats`` (caseData: ParseLocalCase) =
    tryParseLocal caseData.Input |> should equal caseData.Expected

[<Theory>]
[<ClassData(typeof<ParseLocalFailureData>)>]
let ``tryParseLocal returns None for invalid text`` (caseData: ParseLocalCase) =
    tryParseLocal caseData.Input |> should equal caseData.Expected

[<CLIMutable>]
type TrimCase = { Input: string; Expected: string }

type TrimCaseData() =
    inherit
        TestCases<TrimCase>(
            [ { Input = null; Expected = "" }
              { Input = ""; Expected = "" }
              { Input = "   "; Expected = "" }
              { Input = "  alpha  "; Expected = "alpha" } ] )

[<Theory>]
[<ClassData(typeof<TrimCaseData>)>]
let ``trimOrEmpty normalizes strings`` (caseData: TrimCase) =
    trimOrEmpty caseData.Input |> should equal caseData.Expected

[<CLIMutable>]
type EqiCase = { A: string; B: string; Expected: bool }

type EqiCaseData() =
    inherit
        TestCases<EqiCase>(
            [ { A = "Foo"; B = "foo"; Expected = true }
              { A = " Foo "; B = "foo"; Expected = true }
              { A = "foo"; B = "bar"; Expected = false }
              { A = ""; B = null; Expected = true } ] )

[<Theory>]
[<ClassData(typeof<EqiCaseData>)>]
let ``eqi compares ignoring case and whitespace`` (caseData: EqiCase) =
    eqi caseData.A caseData.B |> should equal caseData.Expected

[<CLIMutable>]
type LocalizedDateCase = { Input: DateTime; Expected: string }

type LocalizedDateData() =
    inherit
        TestCases<LocalizedDateCase>(
            [ { Input = DateTime(2025, 12, 5); Expected = "Dec 5 2025" }
              { Input = DateTime(2024, 1, 1); Expected = "Jan 1 2024" } ] )

[<Theory>]
[<ClassData(typeof<LocalizedDateData>)>]
let ``localizedDate formats en-US short date`` (caseData: LocalizedDateCase) =
    localizedDate caseData.Input |> should equal caseData.Expected

[<CLIMutable>]
type LocalizedTimeCase = { Input: DateTime; Expected: string }

type LocalizedTimeData() =
    inherit
        TestCases<LocalizedTimeCase>(
            [ { Input = DateTime(2025, 12, 5, 13, 5, 0); Expected = "1:05 PM" }
              { Input = DateTime(2025, 12, 5, 0, 15, 0); Expected = "12:15 AM" }
              { Input = DateTime(2025, 12, 5, 12, 0, 0); Expected = "12:00 PM" } ] )

[<Theory>]
[<ClassData(typeof<LocalizedTimeData>)>]
let ``localizedTime formats 12-hour clock`` (caseData: LocalizedTimeCase) =
    localizedTime caseData.Input |> should equal caseData.Expected

[<CLIMutable>]
type TryPropCase =
    { Json: string
      Property: string
      Expected: string option }

type TryPropData() =
    inherit
        TestCases<TryPropCase>(
            [ { Json = """{"name":"Assignr","count":5}"""
                Property = "name"
                Expected = Some "Assignr" }
              { Json = """{"name":"Assignr"}"""
                Property = "missing"
                Expected = None } ] )

[<Theory>]
[<ClassData(typeof<TryPropData>)>]
let ``tryProp fetches optional JSON properties`` (caseData: TryPropCase) =
    let json = JsonDocument.Parse(caseData.Json).RootElement
    tryProp json caseData.Property |> Option.map (fun e -> e.GetString()) |> should equal caseData.Expected

[<CLIMutable>]
type FindStrCase =
    { Json: string
      Names: string list
      Expected: string option }

type FindStrData() =
    inherit
        TestCases<FindStrCase>(
            [ { Json = """{"title":"Hello","name":"World"}"""
                Names = [ "missing"; "title"; "name" ]
                Expected = Some "Hello" }
              { Json = """{"value":5}"""
                Names = [ "value"; "fallback" ]
                Expected = None } ] )

[<Theory>]
[<ClassData(typeof<FindStrData>)>]
let ``findStr scans multiple candidate properties`` (caseData: FindStrCase) =
    let json = JsonDocument.Parse(caseData.Json).RootElement
    findStr json caseData.Names |> should equal caseData.Expected

[<CLIMutable>]
type ToUtcCase =
    { TimeZoneId: string
      Local: DateTime
      ExpectedUtc: DateTime }

type ToUtcData() =
    inherit
        TestCases<ToUtcCase>(
            [ { TimeZoneId = "America/Chicago"
                Local = DateTime(2025, 11, 9, 7, 0, 0)
                ExpectedUtc = DateTime.SpecifyKind(DateTime(2025, 11, 9, 13, 0, 0), DateTimeKind.Utc) }
              { TimeZoneId = "America/New_York"
                Local = DateTime(2025, 11, 9, 7, 0, 0)
                ExpectedUtc = DateTime.SpecifyKind(DateTime(2025, 11, 9, 12, 0, 0), DateTimeKind.Utc) } ] )

[<Theory>]
[<ClassData(typeof<ToUtcData>)>]
let ``toUtc converts local time respecting timezone`` (caseData: ToUtcCase) =
    let tz = TimeZoneInfo.FindSystemTimeZoneById(caseData.TimeZoneId)
    let actual = toUtc tz caseData.Local
    actual.UtcDateTime |> should equal caseData.ExpectedUtc
