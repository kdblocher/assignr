namespace AssignrImport

open System
open System.Text

module Interactive =
    open AssignrImport.Cli

    type PromptResult =
        { Value: string
          UsedDefault: bool }

    type ChoiceOption =
        { Value: string
          Label: string }

    let private friendlyName arg =
        match arg with
        | "site-id" -> "Assignr site ID"
        | "league" -> "Assignr league name"
        | "venue" -> "Default venue name"
        | "tz" -> "Time zone (IANA, e.g. America/Chicago)"
        | "import-kind" -> "Import kind"
        | "export-kind" -> "Export kind"
        | "import" -> "Path to your export file"
        | "my-name" -> "Your name (used for --assignments=me)"
        | "client-id" -> "Assignr client id"
        | "client-secret" -> "Assignr client secret"
        | _ -> arg

    let private isSecret arg =
        match arg with
        | "client-secret" -> true
        | _ -> false

    let private isBool arg =
        match arg with
        | "dry-run"
        | "include-unassigned"
        | "dedup"
        | "canonicalize-venues" -> true
        | _ -> false

    let private choiceOptions arg =
        match arg with
        | "import-kind" ->
            [ { Value = "arbiter"; Label = "1) Arbiter (TXT export)" }
              { Value = "gameofficials"; Label = "2) GameOfficials" }
              { Value = "gotsport"; Label = "3) GotSport" }
              { Value = "alliance"; Label = "4) Alliance friendlies (CSV grid)" } ]
            |> Some
        | "export-kind" ->
            [ { Value = "assignr-api"; Label = "1) Assignr API (create games immediately)" }
              { Value = "assignr-csv"; Label = "2) Assignr CSV (download a file)" } ]
            |> Some
        | _ -> None

    let private mask value =
        if String.IsNullOrWhiteSpace value then
            value
        else
            let len = value.Length

            if len <= 4 then
                String.replicate len "*"
            else
                value.Substring(0, 2) + String.replicate (len - 4) "*" + value.Substring(len - 2)

    let private readSecret () =
        let buffer = StringBuilder()
        let mutable doneReading = false

        while not doneReading do
            let key = Console.ReadKey true

            match key.Key with
            | ConsoleKey.Enter ->
                Console.WriteLine()
                doneReading <- true
            | ConsoleKey.Backspace when buffer.Length > 0 ->
                buffer.Remove(buffer.Length - 1, 1) |> ignore
                Console.Write("\b \b")
            | _ when not (Char.IsControl key.KeyChar) ->
                buffer.Append(key.KeyChar) |> ignore
                Console.Write("*")
            | _ -> ()

        buffer.ToString()

    let private readStandard () =
        Console.ReadLine() |> Option.ofObj |> Option.defaultValue String.Empty

    let rec private promptValue promptText hideInput defaultValue choices isBoolPrompt =
        if hideInput |> not then
            match choices with
            | Some opts ->
                let optsArray = List.toArray opts
                for opt in optsArray do
                    Console.WriteLine("  " + opt.Label)
            | None when isBoolPrompt -> Console.WriteLine("  Choices: [Y]es / [N]o")
            | _ -> ()

        Console.Write(promptText + ": ")
        let value =
            if hideInput then
                readSecret()
            else
                readStandard()

        let trimmed = value.Trim()

        if String.IsNullOrWhiteSpace trimmed then
            match defaultValue with
            | Some dv -> { Value = dv; UsedDefault = true }
            | None ->
                Console.WriteLine("  value is required")
                promptValue promptText hideInput defaultValue choices isBoolPrompt
        else if isBoolPrompt then
            match trimmed.ToLowerInvariant() with
            | "y"
            | "yes" -> { Value = "true"; UsedDefault = false }
            | "n"
            | "no" -> { Value = "false"; UsedDefault = false }
            | _ ->
                Console.WriteLine("  please enter Y or N")
                promptValue promptText hideInput defaultValue choices isBoolPrompt
        else
            match choices with
            | Some opts ->
                let optsArray = List.toArray opts
                let tryByIndex () =
                    match Int32.TryParse trimmed with
                    | true, idx when idx >= 1 && idx <= optsArray.Length -> Some optsArray.[idx - 1].Value
                    | _ -> None

                let tryByValue () =
                    optsArray
                    |> Array.tryFind (fun opt ->
                        opt.Value.Equals(trimmed, StringComparison.OrdinalIgnoreCase)
                        || opt.Label.EndsWith(trimmed, StringComparison.OrdinalIgnoreCase))
                    |> Option.map (fun opt -> opt.Value)

                match tryByIndex () |> Option.orElseWith tryByValue with
                | Some v -> { Value = v; UsedDefault = false }
                | None ->
                    Console.WriteLine("  please choose one of the listed options")
                    promptValue promptText hideInput defaultValue choices isBoolPrompt
            | None -> { Value = trimmed; UsedDefault = false }

    let promptMissing (request: MissingValueRequest) =
        let argName = request.Arg
        let choices = choiceOptions argName
        let boolPrompt = isBool argName
        let defaultDisplay =
            match choices with
            | Some opts ->
                request.DefaultValue
                |> Option.bind (fun dv ->
                    opts
                    |> List.tryFind (fun opt -> opt.Value.Equals(dv, StringComparison.OrdinalIgnoreCase))
                    |> Option.map (fun opt -> opt.Label))
            | None when boolPrompt ->
                request.DefaultValue
                |> Option.map (fun dv ->
                    if dv.Equals("true", StringComparison.OrdinalIgnoreCase) then "Yes" else "No")
            | _ ->
                match request.DefaultValue with
                | Some dv when isSecret argName -> Some(mask dv)
                | other -> other

        let basePrompt =
            let details =
                [ Some(sprintf "--%s" argName)
                  request.ConfigKey |> Option.map (fun key -> sprintf "config:%s" key)
                  request.EnvVar ]
                |> List.choose id

            if List.isEmpty details then
                friendlyName argName
            else
                sprintf "%s (%s)" (friendlyName argName) (String.Join(", ", details))

        let promptText =
            match defaultDisplay with
            | Some dv when not (String.IsNullOrWhiteSpace dv) ->
                sprintf "%s (ENTER = use %s)" basePrompt dv
            | _ -> basePrompt

        promptValue promptText (isSecret argName) request.DefaultValue choices boolPrompt |> Some
