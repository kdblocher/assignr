namespace AssignrImport

open System
open System.Text.RegularExpressions
open AssignrImport.Core

module Transform =

    let private ageGroupRegex =
        Regex(
            @"(?i)\b(U\d{1,2}|Varsity|JV(?:[ -]?[AB])?|Freshman|Sophomore|Frosh(?:-|\s)?Soph)\b",
            RegexOptions.Compiled
        )

    let private normalizeAG (s: string) =
        let t = if isNull s then "" else s.Trim()

        if Regex.IsMatch(t, @"(?i)^U\d{1,2}$") then
            t.ToUpperInvariant()
        else
            match t.Trim().ToLowerInvariant() with
            | "varsity"
            | "v" -> "Varsity"
            | "jv"
            | "jva"
            | "jv a"
            | "jv-a"
            | "jvb"
            | "jv b"
            | "jv-b" -> "JV"
            | "freshman"
            | "frosh" -> "Freshman"
            | "sophomore"
            | "soph" -> "Sophomore"
            | "frosh-soph"
            | "frosh soph" -> "Freshman"
            | other -> other

    let private parseAgToken (s: string) =
        match normalizeAG s with
        | "Varsity" -> Some AgeGroup.Varsity
        | "JV" -> Some AgeGroup.JV
        | "Freshman" -> Some AgeGroup.Freshman
        | "Sophomore" -> Some AgeGroup.Sophomore
        | other when other.StartsWith("U") ->
            match System.Int32.TryParse(other.TrimStart('U')) with
            | true, n -> Some(AgeGroup.U n)
            | _ -> Some(AgeGroup.Other other)
        | other -> Some(AgeGroup.Other other)

    let private inferAgeGroups (comp: string option) : AgeGroup list =
        match comp with
        | None -> []
        | Some s when System.String.IsNullOrWhiteSpace s -> []
        | Some s ->
            ageGroupRegex.Matches(s)
            |> Seq.cast<Match>
            |> Seq.choose (fun m -> parseAgToken m.Value)
            |> Seq.distinct
            |> Seq.truncate 2
            |> Seq.toList

    let expand (input: GameInput) : GameInstance list =
        let groups =
            match inferAgeGroups input.Competition with
            | g1 :: g2 :: _ -> [ g1; g2 ]
            | [ g1 ] -> [ g1 ]
            | [] -> [ AgeGroup.Varsity ]

        match groups with
        | g1 :: g2 :: _ ->
            let offsetMin =
                match g1 with
                | AgeGroup.Varsity -> 120
                | _ -> 90

            [ { ID = input.ID
                Venue = input.Venue
                StartLocal = input.StartLocal
                Home = input.Home
                Away = input.Away
                Notes = input.Notes
                AgeGroup = g1
                Officials = input.Officials }
              { ID = input.ID
                Venue = input.Venue
                StartLocal = input.StartLocal.AddMinutes(float offsetMin)
                Home = input.Home
                Away = input.Away
                Notes = input.Notes
                AgeGroup = g2
                Officials = input.Officials } ]
        | [ g1 ] ->
            [ { ID = input.ID
                Venue = input.Venue
                StartLocal = input.StartLocal
                Home = input.Home
                Away = input.Away
                Notes = input.Notes
                AgeGroup = g1
                Officials = input.Officials } ]
        | _ -> []
