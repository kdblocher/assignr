namespace AssignrImport

open System
open AssignrImport.Core

module Ports =

    type AssignMode =
        | AssignNone
        | AssignMe
        | AssignAll

    type ImportKind =
        | Arbiter
        | GameOfficials
        | GotSport
        | Alliance

    type ExportKind =
        | AssignrApiExport
        | AssignrCsvExport

    /// Importer path * myName -> generic games
    type Importer = string -> string option -> GameInput list

    /// Shape of an existing Assignr game (used for dedupe + exporter decisions)
    type ExistingGame =
        { Id: string
          Date: DateTimeOffset
          Home: string
          Away: string
          Venue: string
          SubVenue: string
          AgeGroup: string }

    /// The pipeline will compute this for exporters (always dedupbed via Assignr API).
    type PlannedExport =
        { Instance: GameInstance
          Existing: ExistingGame option }

    /// Unified exporter interface (API or CSV)
    type Exporter = { Execute: PlannedExport list -> unit }
