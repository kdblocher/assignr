namespace AssignrImport

open System

module Core =

    type Role =
        | Referee
        | AssistantReferee

        override x.ToString() =
            match x with
            | Referee -> "Referee"
            | AssistantReferee -> "Assistant Referee"

    let roleAbbrev =
        function
        | Referee -> "R"
        | AssistantReferee -> "AR"

    type Official = { Name: string; Role: Role }

    type Pattern =
        | Dual of string * string
        | Triple of string * string * string

    module Pattern =
        let private isBlank (s: string) = System.String.IsNullOrWhiteSpace s

        let isEmpty =
            function
            | Dual(a, b) -> isBlank a && isBlank b
            | Triple(a, b, c) -> isBlank a && isBlank b && isBlank c

        let toAssignrName =
            function
            | Dual _ -> "Dual"
            | Triple _ -> "Diagonal (3)"

        let toCsvTriplet =
            function
            | Dual(a, b) -> a, b, "" // fill 1,2
            | Triple(a, b, c) -> a, b, c // fill 1,2,3

    type AgeGroup =
        | Varsity
        | JV

    module AgeGroup =
        let toAssignrName =
            function
            | Varsity -> "Varsity"
            | JV -> "JV"

    type Gender =
        | Boys
        | Girls
        | Unknown

    module Gender =
        let toString =
            function
            | Boys -> "Boys"
            | Girls -> "Girls"
            | Unknown -> ""

        let ofText (s: string) =
            if String.IsNullOrWhiteSpace s then
                Unknown
            else
                let t = s.Trim()

                if t.StartsWith("Boys", StringComparison.OrdinalIgnoreCase) then
                    Boys
                elif t.StartsWith("Girls", StringComparison.OrdinalIgnoreCase) then
                    Girls
                else
                    Unknown

    type GameInput =
        { ID: string
          Venue: string
          Date: DateTime
          AgeSequence: AgeGroup list
          Gender: Gender
          Home: string
          Away: string
          Notes: string
          Officials: (Role * string) list }

    type GameInstance =
        { ID: string
          Venue: string
          Date: DateTime
          AgeGroup: AgeGroup
          Gender: Gender
          Home: string
          Away: string
          Notes: string
          Pattern: Pattern }
