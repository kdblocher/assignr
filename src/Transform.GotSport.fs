namespace AssignrImport.Transform

open AssignrImport.Core
open AssignrImport.Cli
open AssignrImport.Util
open AssignrImport.Ports

module GotSport =

    // Keep distinct, non-blank names (case-insensitive)
    let private distinctNames (xs: string list) =
        xs
        |> List.map trimOrEmpty
        |> List.filter (fun s -> not (System.String.IsNullOrWhiteSpace s))
        |> List.distinctBy (fun s -> s.ToLowerInvariant())

    // Pick up to 3 names, preferring 1 CR + 2 ARs
    let private namesFromOfficials (officials: (Role * string) list) : string list =
        let refs =
            officials
            |> List.choose (function
                | (Role.Referee, n) -> Some n
                | _ -> None)
            |> distinctNames

        let ars =
            officials
            |> List.choose (function
                | (Role.AssistantReferee, n) -> Some n
                | _ -> None)
            |> distinctNames

        match refs, ars with
        | r1 :: _, a1 :: a2 :: _ -> [ r1; a1; a2 ]
        | r1 :: _, a1 :: _ -> [ r1; a1 ]
        | r1 :: _, [] -> [ r1 ]
        | [], a1 :: a2 :: _ -> [ a1; a2 ]
        | [], a1 :: _ -> [ a1 ]
        | _ -> []

    let private decidePattern (ageGroup: AgeGroup) : Pattern =
        match ageGroup with
        | AgeGroup.Other s when s.StartsWith("U8") || s.StartsWith("U9") -> Pattern.Solo("")
        | AgeGroup.Other s when s.StartsWith("U10") -> Pattern.Dual("", "")
        | _ -> Pattern.Triple("", "", "")

    let private patternOf (ageGroup: AgeGroup) (names: string list) =
        match names |> distinctNames with
        | a :: b :: c :: _ -> Pattern.Triple(a, b, c)
        | a :: b :: _ -> Pattern.Dual(a, b)
        | a :: _ -> Pattern.Solo(a)
        | _ -> decidePattern ageGroup

    // Keep only my name when --assignments=me
    let private keepOnlyMyName (myName: string) (pat: Pattern) =
        let keep s = if eqi s myName then s else ""

        match pat with
        | Pattern.Solo(a) -> Pattern.Solo(keep a)
        | Pattern.Dual(a, b) -> Pattern.Dual(keep a, keep b)
        | Pattern.Triple(a, b, c) -> Pattern.Triple(keep a, keep b, keep c)

    let private applyAssignmentMode (mode: AssignMode) (myName: string option) (pat: Pattern) =
        match mode with
        | AssignMode.AssignAll -> pat
        | AssignMode.AssignMe -> keepOnlyMyName (Option.get myName) pat
        | AssignMode.AssignNone ->
            match pat with
            | Pattern.Solo _ -> Pattern.Solo("")
            | Pattern.Dual _ -> Pattern.Dual("", "")
            | Pattern.Triple _ -> Pattern.Triple("", "", "")

    /// One CSV row = one instance; now with official names propagated into Pattern
    let expand (cli: CliArgs) (g: GameInput) : GameInstance list =
        let age = g.AgeSequence |> List.tryHead |> Option.defaultValue (AgeGroup.Other "")
        let pat0 = g.Officials |> namesFromOfficials |> patternOf age
        let pat = applyAssignmentMode cli.assignments cli.myName pat0

        [ { Details = g.Details
            AgeGroup = age
            Pattern = pat } ]
