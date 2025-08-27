namespace AssignrImport.Transform

open System
open AssignrImport.Core
open AssignrImport.Cli

module GotSport =

    let private decidePattern (ageGroup: AgeGroup) : Pattern =
        // TODO
        Pattern.Triple("", "", "")

    /// No splitting (one CSV row = one instance)
    let expand (_cli: CliArgs) (g: GameInput) : GameInstance list =
        let ageGroup = g.AgeSequence.[0]

        [ { Details = g.Details
            AgeGroup = ageGroup
            Pattern = decidePattern ageGroup } ]
