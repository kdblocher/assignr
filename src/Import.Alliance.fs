// Import.Alliance.fs
namespace AssignrImport.Import

open System
open System.Globalization
open System.IO
open System.Text.RegularExpressions
open AssignrImport
open AssignrImport.Core
open AssignrImport.Util

/// Parses the hand-formatted Alliance friendlies schedule grid: a title cell holds
/// the game date (year from the file name if absent), a "<Venue> Field #:" cell names
/// the venue, "7v7"-style rows mark format sections, and game rows read
/// "Home,vs,Away,Time,Field,Duration,,C fee,AR1 fee,AR2 fee,...". Fee cells carry no
/// names but set the crew size (encoded as blank-named officials); "no refs" games are skipped.
module Alliance =

    let private monthDayRe =
        Regex(
            @"\b(jan(?:uary)?|feb(?:ruary)?|mar(?:ch)?|apr(?:il)?|may|jun(?:e)?|jul(?:y)?|aug(?:ust)?|sep(?:t(?:ember)?)?|oct(?:ober)?|nov(?:ember)?|dec(?:ember)?)\b\.?\s+(\d{1,2})(?:st|nd|rd|th)?(?:\D{1,5}(\d{4}))?",
            RegexOptions.IgnoreCase
        )

    let private monthNumber (name: string) =
        match name.Substring(0, 3).ToLowerInvariant() with
        | "jan" -> 1
        | "feb" -> 2
        | "mar" -> 3
        | "apr" -> 4
        | "may" -> 5
        | "jun" -> 6
        | "jul" -> 7
        | "aug" -> 8
        | "sep" -> 9
        | "oct" -> 10
        | "nov" -> 11
        | "dec" -> 12
        | _ -> 0

    /// "Saturday, Aug 29th" / "August 29th, 2026" -> (month, day, year option)
    let private tryMonthDay (text: string) =
        let m = monthDayRe.Match(text)

        if m.Success then
            let month = monthNumber m.Groups.[1].Value
            let day = int m.Groups.[2].Value

            let year =
                if m.Groups.[3].Success then
                    Some(int m.Groups.[3].Value)
                else
                    None

            if month >= 1 && day >= 1 && day <= 31 then
                Some(month, day, year)
            else
                None
        else
            None

    let private venueRe = Regex(@"^(.+?)\s+Field\s*#", RegexOptions.IgnoreCase)

    let private sectionRe = Regex(@"^\d{1,2}v\d{1,2}$", RegexOptions.IgnoreCase)

    let private parseTime (s: string) =
        let fmts = [| "h:mmtt"; "hh:mmtt"; "h:mm tt"; "hh:mm tt"; "H:mm"; "HH:mm" |]
        let mutable tm = Unchecked.defaultof<DateTime>

        if
            DateTime.TryParseExact(trimOrEmpty s, fmts, CultureInfo("en-US"), DateTimeStyles.NoCurrentDateDefault, &tm)
        then
            Some tm.TimeOfDay
        else
            None

    let private cellAt (cells: string[]) i =
        if i < cells.Length then trimOrEmpty cells.[i] else ""

    // Fee columns: 7 = center, 8 = AR1, 9 = AR2. A non-blank fee means the slot exists.
    let private officialsOfFees (cells: string[]) : (Role * string) list =
        [ if cellAt cells 7 <> "" then Role.Referee, ""
          if cellAt cells 8 <> "" then Role.AssistantReferee, ""
          if cellAt cells 9 <> "" then Role.AssistantReferee, "" ]

    let private isNoRefs (cells: string[]) =
        (cellAt cells 7).ToLowerInvariant().Contains("no ref")

    let private genderOfTeams (home: string) (away: string) =
        let t = (home + " " + away).ToLowerInvariant()

        if t.Contains("girl") then Gender.Girls
        elif t.Contains("boy") then Gender.Boys
        else Gender.Unknown

    let private ageRe = Regex(@"\bU\s*-?\s*(\d{1,2})", RegexOptions.IgnoreCase)

    let private ageOfTeams (section: string) (home: string) (away: string) =
        let tryAge (s: string) =
            let m = ageRe.Match(s)

            if m.Success then
                Some(AgeGroup.Other("U" + m.Groups.[1].Value))
            else
                None

        tryAge home
        |> Option.orElse (tryAge away)
        |> Option.defaultValue (AgeGroup.Other section)

    let read (path: string) (_myName: string option) : GameInput list =
        let rows =
            File.ReadAllLines path
            |> Array.map (parseCsvLine >> List.toArray)

        let fileName = Path.GetFileNameWithoutExtension path
        let fileDate = tryMonthDay fileName

        let fileYear =
            let m = Regex.Match(fileName, @"\b(20\d{2})\b")
            if m.Success then Some(int m.Groups.[1].Value) else None

        let sheetDate =
            rows |> Seq.collect id |> Seq.tryPick tryMonthDay

        let date =
            match sheetDate |> Option.orElse fileDate with
            | Some(month, day, year) ->
                let year =
                    year
                    |> Option.orElse (fileDate |> Option.bind (fun (_, _, y) -> y))
                    |> Option.orElse fileYear
                    |> Option.defaultValue DateTime.Today.Year

                DateTime(year, month, day)
            | None -> failwithf "Could not find a game date in the sheet or file name of '%s'" path

        let venue =
            rows
            |> Seq.collect id
            |> Seq.tryPick (fun c ->
                let m = venueRe.Match(c)
                if m.Success then Some(m.Groups.[1].Value.Trim()) else None)
            |> Option.defaultValue ""

        let _, gamesRev, noRefs =
            rows
            |> Array.fold
                (fun (section, acc, skipped) cells ->
                    let c0 = cellAt cells 0

                    if sectionRe.IsMatch c0 then
                        c0, acc, skipped
                    elif cells.Length >= 6 && eqi (cellAt cells 1) "vs" then
                        let home = c0
                        let away = cellAt cells 2

                        match parseTime (cellAt cells 3) with
                        | Some t when home <> "" && away <> "" ->
                            if isNoRefs cells then
                                section, acc, skipped + 1
                            else
                                let notes =
                                    [ section; cellAt cells 5 ]
                                    |> List.filter (fun s -> not (String.IsNullOrWhiteSpace s))
                                    |> String.concat " | "

                                let game =
                                    { Details =
                                        { ID = ""
                                          Date = date + t
                                          Venue = venue
                                          SubVenue = cellAt cells 4
                                          Home = home
                                          Away = away
                                          Gender = genderOfTeams home away
                                          Notes = notes }
                                      AgeSequence = [ ageOfTeams section home away ]
                                      Officials = officialsOfFees cells }

                                section, game :: acc, skipped
                        | _ -> section, acc, skipped
                    else
                        section, acc, skipped)
                ("", [], 0)

        if noRefs > 0 then
            Log.info "Alliance: skipped %d 'no refs' game(s)" noRefs

        List.rev gamesRev
