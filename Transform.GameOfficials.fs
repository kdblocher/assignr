// Transform.GameOfficials.fs
namespace AssignrImport.Transform

open System
open AssignrImport.Core
open AssignrImport.Cli
open AssignrImport.Util

module GameOfficials =

    let private ageToNote (age: AgeGroup) =
        match age with
        | AgeGroup.Over30 -> Some "Over 30"
        | AgeGroup.Other s ->
            let trimmed = trimOrEmpty s
            if String.IsNullOrWhiteSpace trimmed then None else Some trimmed
        | AgeGroup.JV -> Some "JV"
        | AgeGroup.Varsity -> Some "Varsity"

    let private normalizeNote (s: string) =
        let trimmed = trimOrEmpty s

        if String.IsNullOrWhiteSpace trimmed || trimmed = "-" then
            None
        else
            Some trimmed

    let private mergeNotes (existing: string) (extra: string option) =
        [ normalizeNote existing
          extra |> Option.bind normalizeNote ]
        |> List.choose id
        |> List.distinct
        |> function
            | [] -> ""
            | parts -> String.Join(" | ", parts)

    let private isIndoorAdult =
        function
        | AgeGroup.Over30 -> true
        | AgeGroup.Other s ->
            let normalized = trimOrEmpty s
            normalized.Equals("Adult", StringComparison.OrdinalIgnoreCase)
        | _ -> false

    /// All GameOfficials imports default to Solo when importing indoor games.
    let expand (_cli: CliArgs) (g: GameInput) : GameInstance list =
        let isSoccerPlanet =
            if String.IsNullOrWhiteSpace g.Details.Venue then
                false
            else
                g.Details.Venue.IndexOf("soccer planet", StringComparison.OrdinalIgnoreCase) >= 0

        let rawAge =
            g.AgeSequence
            |> List.tryHead
            |> Option.defaultValue (AgeGroup.Other "")

        let ageGroup =
            if isSoccerPlanet then
                let indoorBucket =
                    if isIndoorAdult rawAge then
                        "Indoor - Adult"
                    else
                        "Indoor - Youth"

                AgeGroup.Other indoorBucket
            else
                rawAge

        let details =
            if isSoccerPlanet then
                let mergedNotes = mergeNotes g.Details.Notes (ageToNote rawAge)
                { g.Details with Notes = mergedNotes }
            else
                g.Details

        let pattern =
            if isSoccerPlanet then
                Pattern.Solo ""
            else
                Pattern.Triple("", "", "")

        let inst =
            { Details = details
              AgeGroup = ageGroup
              Pattern = pattern }

        [ inst ]
