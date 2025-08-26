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

    type AgeGroup =
        | Varsity
        | JV
        | Freshman
        | Sophomore
        | U of int
        | Other of string

    module AgeGroup =
        let toAssignrName =
            function
            | Varsity -> "Varsity"
            | JV -> "JV"
            | Freshman -> "Freshman"
            | Sophomore -> "Sophomore"
            | U n -> sprintf "U%d" n
            | Other s -> s

    type GameInput =
        { ID: string option
          LeagueOpt: string option
          Venue: string
          StartLocal: DateTime
          Home: string
          Away: string
          Notes: string
          Competition: string option
          Officials: Official list }

    type GameInstance =
        { ID: string option
          Venue: string
          StartLocal: DateTime
          Home: string
          Away: string
          Notes: string
          AgeGroup: AgeGroup
          Officials: Official list }
