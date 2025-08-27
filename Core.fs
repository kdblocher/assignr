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
        | Solo of string
        | Dual of string * string
        | Triple of string * string * string


    module Pattern =
        let private isBlank (s: string) = System.String.IsNullOrWhiteSpace s

        let isEmpty =
            function
            | Solo(a) -> isBlank a
            | Dual(a, b) -> isBlank a && isBlank b
            | Triple(a, b, c) -> isBlank a && isBlank b && isBlank c

        let toAssignrName =
            function
            | Solo _ -> "Solo"
            | Dual _ -> "Dual"
            | Triple _ -> "Diagonal (3)"

        let toCsvTriplet =
            function
            | Solo(a) -> a, "", ""
            | Dual(a, b) -> a, b, "" // fill 1,2
            | Triple(a, b, c) -> a, b, c // fill 1,2,3

    type AgeGroup =
        | JV
        | Varsity
        | Over30
        | Other of string

    module AgeGroup =
        let toString =
            function
            | JV -> "JV"
            | Varsity -> "Varsity"
            | Over30 -> "O30"
            | Other s -> s

    type Gender =
        | Boys
        | Girls
        | Coed
        | Unknown

    module Gender =
        let toString =
            function
            | Boys -> "Boys"
            | Girls -> "Girls"
            | Coed -> "Coed"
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
          SubVenue: string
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
          SubVenue: string
          Date: DateTime
          AgeGroup: AgeGroup
          Gender: Gender
          Home: string
          Away: string
          Notes: string
          Pattern: Pattern }
