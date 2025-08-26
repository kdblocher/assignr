namespace AssignrImport

open System
open AssignrImport.Core

module Ports =

    type AssignMode =
        | AssignNone
        | AssignMe
        | AssignAll

    type Importer = string -> string -> GameInput list

    type ExistingGame =
        { Id: int
          StartsAt: DateTimeOffset
          HomeTeam: string
          AwayTeam: string
          Location: string
          AgeGroup: string }

    type Exporter =
        { FetchExisting: unit -> ExistingGame list
          IsDuplicate: ExistingGame -> GameInstance -> bool
          Create: GameInstance -> int }
