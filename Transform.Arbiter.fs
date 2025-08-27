namespace AssignrImport.Transform

open System
open AssignrImport.Core
open AssignrImport.Cli
open AssignrImport.Ports
open AssignrImport.Util

module Arbiter =

    let private minutesFor =
        function
        | AgeGroup.Varsity -> 120
        | AgeGroup.JV -> 90
        | ag -> ag.ToString() |> failwithf "Unsupported age group %s"

    let private norm (s: string) =
        if String.IsNullOrWhiteSpace s then
            ""
        else
            s.Trim().ToLowerInvariant()

    let private uniqueOfficialCount (officials: (Role * string) list) =
        officials
        |> List.map snd
        |> List.filter (fun n -> not (String.IsNullOrWhiteSpace n))
        |> List.distinctBy norm
        |> List.length

    let private firstOrEmpty (xs: string list) =
        xs |> List.tryHead |> Option.defaultValue ""

    let private secondOrEmpty (xs: string list) =
        xs |> List.tryItem 1 |> Option.defaultValue ""

    /// Compute the base pattern (and names) for an instance before assignment filtering.
    /// - If there are 3+ unique officials overall:
    ///     Varsity -> Triple(Ref, AR1, AR2)
    ///     JV      -> Dual(AR1, AR2)
    /// - If exactly 2 unique officials overall -> Dual for *both* instances.
    let private basePattern (age: AgeGroup) (officials: (Role * string) list) : Pattern =
        let refs =
            officials
            |> List.choose (function
                | Role.Referee, n -> Some n
                | _ -> None)

        let ars =
            officials
            |> List.choose (function
                | Role.AssistantReferee, n -> Some n
                | _ -> None)

        let total = uniqueOfficialCount officials

        match total, age with
        | n, AgeGroup.Varsity when n >= 3 ->
            let r = refs |> firstOrEmpty
            let a1 = ars |> firstOrEmpty
            let a2 = ars |> secondOrEmpty
            Pattern.Triple(r, a1, a2)

        | n, AgeGroup.JV when n >= 3 ->
            let a1 = ars |> firstOrEmpty
            let a2 = ars |> secondOrEmpty
            Pattern.Dual(a1, a2)

        | _ ->
            // Exactly two unique officials overall -> Dual for any age.
            match refs, ars with
            | r :: _, a :: _ -> Pattern.Dual(r, a) // prefer (Ref, AR) if present
            | _ ->
                // fall back to first two by original appearance (de-duplicated case-insensitively)
                let byOrder =
                    officials
                    |> List.map snd
                    |> List.filter (fun s -> not (String.IsNullOrWhiteSpace s))
                    |> List.distinctBy norm

                Pattern.Dual(firstOrEmpty byOrder, secondOrEmpty byOrder)


    /// Keep only my name in the pattern (blank all other slots).
    let private keepOnlyMyName (myName: string) (pat: Pattern) : Pattern =
        let maskName a = if eqi a myName then a else ""

        match pat with
        | Pattern.Solo(a) -> Pattern.Solo(maskName a)
        | Pattern.Dual(a, b) -> Pattern.Dual(maskName a, maskName b)
        | Pattern.Triple(a, b, c) -> Pattern.Triple(maskName a, maskName b, maskName c)

    /// Filter names inside a Pattern based on --assignments.
    let private applyAssignmentMode
        (mode: AssignMode)
        (myName: string)
        (_officials: (Role * string) list) // no longer needed for logic
        (_age: AgeGroup)
        (pat: Pattern)
        : Pattern =
        match mode with
        | AssignMode.AssignNone -> // blank everything
            match pat with
            | Pattern.Solo _ -> Pattern.Solo("")
            | Pattern.Dual _ -> Pattern.Dual("", "")
            | Pattern.Triple _ -> Pattern.Triple("", "", "")
        | AssignMode.AssignAll -> pat // keep everyone
        | AssignMode.AssignMe -> keepOnlyMyName myName pat

    let private suffix (id: string) (age: AgeGroup) =
        if System.String.IsNullOrWhiteSpace id then
            id
        else
            match age with
            | AgeGroup.Varsity -> id
            | AgeGroup.JV ->
                if id.EndsWith("-JV", System.StringComparison.OrdinalIgnoreCase) then
                    id
                else
                    id + "-JV"
            | ag -> ag.ToString() |> failwithf "Unsupported age group %s"


    /// Expand a GameInput into 1–2 GameInstances, deciding *both* timing and Pattern(names).
    /// Note: we use cli.assignments and cli.myName here to decide how many names to keep.
    let expand (cli: CliArgs) (g: GameInput) : GameInstance list =
        let make age date =
            let basePat = basePattern age g.Officials
            let pat = applyAssignmentMode cli.assignments cli.myName g.Officials age basePat

            { ID = suffix g.ID age
              Date = date
              Venue = g.Venue
              SubVenue = g.SubVenue
              Home = g.Home
              Away = g.Away
              AgeGroup = age
              Notes = g.Notes
              Gender = g.Gender
              Pattern = pat }

        match g.AgeSequence with
        | a1 :: a2 :: _ ->
            let first = make a1 g.Date
            let second = make a2 (g.Date.AddMinutes(float (minutesFor a1)))
            [ first; second ]
        | a1 :: _ -> [ make a1 g.Date ]
        | [] -> failwith "Empty age sequence"
