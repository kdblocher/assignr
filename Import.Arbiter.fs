namespace AssignrImport

open System
open System.IO
open System.Text.RegularExpressions
open AssignrImport.Core
open AssignrImport.Util
open AssignrImport.Log

module Import =
    module Arbiter =

        let private isGameLine (s: string) =
            not (String.IsNullOrWhiteSpace s) && Char.IsDigit s.[0] && s.Contains(",")

        let private isOfficialLine (s: string) =
            s.StartsWith("Referee,", StringComparison.OrdinalIgnoreCase)
            || s.StartsWith("AR,", StringComparison.OrdinalIgnoreCase)
            || s.StartsWith("Asst", StringComparison.OrdinalIgnoreCase)

        let private parseRole (label: string) =
            if label.StartsWith("Ref", StringComparison.OrdinalIgnoreCase) then
                Role.Referee
            else
                Role.AssistantReferee

        let read (path: string) (_myName: string) : GameInput list =
            let lines = File.ReadAllLines(path)
            let fixtures = ResizeArray<GameInput>()
            let mutable i = 0

            while i < lines.Length do
                let line = lines.[i].Trim()

                if
                    String.IsNullOrWhiteSpace line
                    || line.StartsWith("Official's Game Schedule", StringComparison.OrdinalIgnoreCase)
                    || line.StartsWith(
                        "Game,Date & Time,Sport & Level,Site,Home,Away",
                        StringComparison.OrdinalIgnoreCase
                    )
                    || line.Contains("Created by ArbiterSports")
                    || line.StartsWith("Page ")
                then
                    i <- i + 1
                elif isGameLine line then
                    let fields = Util.parseCsvLine line

                    if fields.Length >= 6 then
                        let arbGameId =
                            let m = Regex.Match(fields.[0].Trim(), @"^\s*(\d+)")
                            if m.Success then Some m.Groups.[1].Value else None

                        let dateTimeRaw = fields.[1]
                        let compRaw = fields.[2]
                        let venue = fields.[3]
                        let home = fields.[4]
                        let away = fields.[5]

                        let dt =
                            Util.tryParseLocal dateTimeRaw
                            |> Option.defaultWith (fun () -> failwithf "Unparseable Date & Time: '%s'" dateTimeRaw)

                        // officials after the game line
                        let roles = ResizeArray<Official>()
                        let mutable j = i + 1

                        while j < lines.Length && isOfficialLine lines.[j] do
                            let row = Util.parseCsvLine lines.[j]

                            if row.Length >= 2 then
                                let label = row.[0].Trim()
                                let name = row.[1].Trim()

                                if not (String.IsNullOrWhiteSpace name) then
                                    roles.Add({ Name = name; Role = parseRole label })

                            j <- j + 1

                        let fx: GameInput =
                            { ID = arbGameId
                              LeagueOpt = None
                              Venue = venue
                              StartLocal = dt
                              Home = home
                              Away = away
                              Notes = ""
                              Competition = Some compRaw
                              Officials = roles |> Seq.toList }

                        let officialsPreview =
                            if roles.Count = 0 then
                                "none"
                            else
                                roles
                                |> Seq.map (fun o -> $"{roleAbbrev o.Role}:{o.Name}")
                                |> String.concat " | "

                        Log.info
                            "[Arbiter] %s %s %s | %s | %s vs %s | officials: %d (%s)"
                            (arbGameId |> Option.defaultValue "<none>")
                            (dt.ToString("yyyy-MM-dd"))
                            (dt.ToString("HH:mm"))
                            venue
                            home
                            away
                            roles.Count
                            officialsPreview

                        fixtures.Add fx
                        i <- j
                    else
                        Log.warn "Skipping malformed game line: %s" line
                        i <- i + 1
                else
                    i <- i + 1

            fixtures |> Seq.toList
