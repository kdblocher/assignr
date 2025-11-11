namespace AssignrImport.Tests

open Xunit

type TestCases<'T>(items: seq<'T>) =
    inherit TheoryData<'T>()

    do
        for item in items do
            base.Add item
