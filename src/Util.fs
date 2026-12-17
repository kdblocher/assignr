namespace AssignrImport

open System
open System.Globalization
open System.Text
open System.Text.Json

module Util =
    let inline trimOrEmpty (s: string | null) =
        match s with
        | null -> ""
        | s -> s.Trim()

    let eqi (a: string | null) (b: string | null) =
        String.Equals(trimOrEmpty a, trimOrEmpty b, StringComparison.OrdinalIgnoreCase)

    /// Minimal CSV line parser (handles quotes, commas, and double-quotes inside fields)
    let parseCsvLine (line: string | null) =
        match line with
        | null -> List.empty
        | line ->
            let res = ResizeArray<string>()
            let sb = StringBuilder()
            let mutable i = 0
            let n = line.Length
            let mutable inQ = false

            while i < n do
                let c = line.[i]

                if inQ then
                    if c = '"' then
                        if i + 1 < n && line.[i + 1] = '"' then
                            sb.Append('"') |> ignore
                            i <- i + 1
                        else
                            inQ <- false
                    else
                        sb.Append(c) |> ignore
                else
                    match c with
                    | ',' ->
                        res.Add(sb.ToString())
                        sb.Clear() |> ignore
                    | '"' -> inQ <- true
                    | _ -> sb.Append(c) |> ignore

                i <- i + 1

            res.Add(sb.ToString())
            res.ToArray() |> Array.map (fun s -> s.Trim()) |> Array.toList

    // Date-time helpers
    let stripParenDay (s: string) =
        System.Text.RegularExpressions.Regex.Replace(s, @"\(\w+\)", "").Replace("  ", " ").Trim()

    let tryParseLocal (s: string) =
        let s' = stripParenDay s

        let formats =
            [| "M/d/yyyy h:mm tt"
               "M/d/yyyy HH:mm"
               "MM/dd/yyyy h:mm tt"
               "MM/dd/yyyy HH:mm"
               "M/d/yyyy"
               "MM/dd/yyyy"
               "yyyy-MM-dd HH:mm"
               "yyyy-MM-dd" |]

        match DateTime.TryParseExact(s', formats, CultureInfo.InvariantCulture, DateTimeStyles.None) with
        | true, dt -> Some dt
        | _ ->
            match DateTime.TryParse(s', CultureInfo.InvariantCulture, DateTimeStyles.None) with
            | true, dt -> Some dt
            | _ -> None

    let localizedDate (dt: DateTime) =
        dt.ToString("MMM d yyyy", CultureInfo("en-US"))

    let localizedTime (dt: DateTime) =
        dt.ToString("h:mm tt", CultureInfo("en-US"))

    // JSON helpers
    let tryProp (el: JsonElement) (name: string) =
        match el.TryGetProperty(name) with
        | true, v -> Some v
        | _ -> None

    let findStr (el: JsonElement) (names: string list) =
        names
        |> List.tryPick (fun n ->
            match tryProp el n with
            | Some v when v.ValueKind = JsonValueKind.String -> Option.ofObj (v.GetString())
            | _ -> None)

    let toUtc (tz: TimeZoneInfo) (dtLocal: DateTime) : DateTimeOffset =
        let unspecified = DateTime.SpecifyKind(dtLocal, DateTimeKind.Unspecified)
        let utc = TimeZoneInfo.ConvertTimeToUtc(unspecified, tz)
        DateTimeOffset(utc)

    module Async =
        let map f op =
            async {
                let! x = op
                let value = f x
                return value
            }
