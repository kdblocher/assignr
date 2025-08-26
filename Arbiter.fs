namespace AssignrImport

open System
open AssignrImport.Domain
open System.IO

module Arbiter =

    let private getRoleName (s: string) =
        if s.StartsWith("Referee", StringComparison.OrdinalIgnoreCase) then
            Some "Referee"
        elif
            s.StartsWith("AR", StringComparison.OrdinalIgnoreCase)
            || s.StartsWith("Asst", StringComparison.OrdinalIgnoreCase)
        then
            Some "Assistant Referee"
        elif s.StartsWith("Assistant", StringComparison.OrdinalIgnoreCase) then
            Some "Assistant Referee"
        else
            None

    let private getRoleLabel (s: string) =
        let parts = Util.parseCsvLine s
        if parts.Length >= 2 then Some(parts.[1].Trim()) else None

    let getRoles (description: string) =
        description.Split("||")
        |> Array.map (fun s ->
            getRoleName s
            |> Option.bind (fun n -> getRoleLabel s |> Option.map (fun l -> l, n)))
        |> Array.choose id

    let detectRole (myName: string) (roles: (string * string) array) =
        roles
        |> Array.tryFind (fun (_, n) -> Util.eqi n myName)
        |> Option.map fst
        |> Option.defaultValue ""

    let read (path: string) (myName: string) : Fixture[] =
        let lines = File.ReadAllLines(path)

        let isGameLine (s: string) =
            s.Length > 0 && Char.IsDigit s[0] && s.Contains(",")

        let isOfficialLine (s: string) =
            s.StartsWith("Referee,", StringComparison.OrdinalIgnoreCase)
            || s.StartsWith("AR,", StringComparison.OrdinalIgnoreCase)
            || s.StartsWith("Asst", StringComparison.OrdinalIgnoreCase)

        let fixtures = ResizeArray<Fixture>()
        let mutable i = 0

        while i < lines.Length do
            let line = lines.[i].Trim()

            if
                String.IsNullOrWhiteSpace line
                || line.StartsWith("Official's Game Schedule", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("Game,Date & Time,Sport & Level,Site,Home,Away", StringComparison.OrdinalIgnoreCase)
                || line.Contains("Created by ArbiterSports")
                || line.StartsWith("Page ")
            then
                i <- i + 1
            elif isGameLine line then
                let fields = Util.parseCsvLine line

                if fields.Length >= 6 then
                    let dateTimeRaw = fields.[1]
                    let comp = fields.[2]
                    let venue = fields.[3]
                    let home = fields.[4]
                    let away = fields.[5]

                    let dt =
                        Util.tryParseLocal dateTimeRaw
                        |> Option.defaultWith (fun () -> failwithf "Unparseable Date & Time: '%s'" dateTimeRaw)

                    let roles = ResizeArray<string * string>()
                    let mutable j = i + 1

                    while j < lines.Length && isOfficialLine lines.[j] do
                        let row = Util.parseCsvLine lines.[j]

                        if row.Length >= 2 then
                            let label = row.[0].Trim()
                            let name = row.[1].Trim()

                            if not (String.IsNullOrWhiteSpace name) then
                                let canon =
                                    if label.StartsWith("Ref", StringComparison.OrdinalIgnoreCase) then
                                        "Referee"
                                    else
                                        "Assistant Referee"

                                roles.Add(canon, name)

                        j <- j + 1

                    let myRole = detectRole myName (roles.ToArray())

                    let fx =
                        { Competition = comp
                          Venue = venue
                          Date = dt.ToString("yyyy-MM-dd")
                          Time = dt.ToString("HH:mm")
                          Home = home
                          Away = away
                          Notes = ""
                          MyRole = myRole
                          Officials = roles.ToArray() }

                    let officialsPreview =
                        if roles.Count = 0 then
                            "none"
                        else
                            roles |> Seq.map (fun (r, n) -> $"{r}:{n}") |> String.concat " | "

                    Log.info
                        "[PARSED] %s %s | %s | %s vs %s | officials: %d (%s) | myRole=%s"
                        fx.Date
                        fx.Time
                        venue
                        home
                        away
                        roles.Count
                        officialsPreview
                        (if String.IsNullOrWhiteSpace myRole then "-" else myRole)

                    fixtures.Add fx
                    i <- j
                else
                    Log.warn "Skipping malformed game line: %s" line
                    i <- i + 1
            else
                i <- i + 1

        fixtures.ToArray()
