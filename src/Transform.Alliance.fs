namespace AssignrImport.Transform

open System.Text.RegularExpressions
open AssignrImport.Core
open AssignrImport.Cli

module Alliance =

    // The importer encodes the sheet's fee columns as blank-named officials;
    // their count is the crew size.
    let private patternOfOfficials (officials: (Role * string) list) =
        match officials.Length with
        | 0 -> None
        | 1 -> Some(Pattern.Solo "")
        | 2 -> Some(Pattern.Dual("", ""))
        | _ -> Some(Pattern.Triple("", "", ""))

    // Fallback for rows with no fee cells: Alliance friendlies run U10 and
    // below solo, U11-U12 dual, older triple.
    let private decidePattern (ageGroup: AgeGroup) =
        let ageNumber =
            match ageGroup with
            | AgeGroup.Other s ->
                let m = Regex.Match(s, @"^U(\d{1,2})$")
                if m.Success then Some(int m.Groups.[1].Value) else None
            | _ -> None

        match ageNumber with
        | Some n when n <= 10 -> Pattern.Solo ""
        | Some n when n <= 12 -> Pattern.Dual("", "")
        | _ -> Pattern.Triple("", "", "")

    /// One sheet row = one instance; the sheet never names officials, so
    /// assignment mode has nothing to filter.
    let expand (_cli: CliArgs) (g: GameInput) : GameInstance list =
        let age = g.AgeSequence |> List.tryHead |> Option.defaultValue (AgeGroup.Other "")

        let pattern =
            patternOfOfficials g.Officials |> Option.defaultValue (decidePattern age)

        [ { Details = g.Details
            AgeGroup = age
            Pattern = pattern } ]
