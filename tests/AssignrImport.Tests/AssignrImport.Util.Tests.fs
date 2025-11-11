module AssignrImport.Tests.UtilTests

open Xunit
open FsUnit.Xunit
open AssignrImport.Util
open AssignrImport.Tests

type CsvCase =
    { Input: string; Expected: string list }

type CsvCaseData() =
    inherit
        TestCases<CsvCase>(
            [ { Input = null; Expected = [] }
              { Input = ""; Expected = [ "" ] }
              { Input = "single"
                Expected = [ "single" ] }
              { Input = "alpha,bravo"
                Expected = [ "alpha"; "bravo" ] }
              { Input = "  alpha  ,  bravo "
                Expected = [ "alpha"; "bravo" ] }
              { Input = "alpha,bravo,"
                Expected = [ "alpha"; "bravo"; "" ] }
              { Input = "\"quoted\""
                Expected = [ "quoted" ] }
              { Input = "\"line\nbreak\",beta"
                Expected = [ "line\nbreak"; "beta" ] }
              { Input = "alpha,\"bravo, charlie\",\"he said \"\"hi\"\"\",delta"
                Expected = [ "alpha"; "bravo, charlie"; "he said \"hi\""; "delta" ] } ]
        )

[<Theory>]
[<ClassData(typeof<CsvCaseData>)>]
let ``parseCsvLine handles mixed formats`` (caseData: CsvCase) =
    parseCsvLine caseData.Input |> should equal caseData.Expected
