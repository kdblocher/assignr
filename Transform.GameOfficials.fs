// Transform.GameOfficials.fs
namespace AssignrImport.Transform

open System
open System.Text.RegularExpressions
open AssignrImport.Core
open AssignrImport.Cli

module GameOfficials =

    // Dial in any source→Assignr value tweaks here
    // Examples:
    //  - Age text like "> 30" → "Over 30"
    //  - Level text "B - Intermediate" could map to a league or note, depending on your Assignr setup
    let private normalizeAge (notes: string) =
        // looks for "Age:<value>" in notes and maps a few common patterns
        let m =
            Regex.Match(notes, @"(?:^|[|]\s*)Age:(?<age>[^|]+)", RegexOptions.IgnoreCase)

        if not m.Success then
            None
        else
            match m.Groups.["age"].Value.Trim() with
            | s when s.StartsWith("> 30") || s.StartsWith(">30") -> Some "Over 30"
            | s when s.StartsWith("> 40") || s.StartsWith(">40") -> Some "Over 40"
            | s -> Some s // default: keep verbatim

    /// All GameOfficials imports are Over30; pattern Solo by default.
    /// Any venue containing "Soccer Planet" is explicitly Solo (hard rule).
    let expand (_cli: CliArgs) (g: GameInput) : GameInstance list =
        let isSoccerPlanet =
            if String.IsNullOrWhiteSpace g.Venue then
                false
            else
                g.Venue.IndexOf("soccer planet", StringComparison.OrdinalIgnoreCase) >= 0

        let pattern =
            if isSoccerPlanet then
                Pattern.Solo ""
            else
                Pattern.Triple("", "", "")

        let inst =
            { ID = g.ID
              Date = g.Date
              Venue = g.Venue
              SubVenue = g.SubVenue
              Home = g.Home
              Away = g.Away
              AgeGroup = g.AgeSequence.[0]
              Notes = g.Notes
              Gender = g.Gender
              Pattern = pattern }

        [ inst ]
