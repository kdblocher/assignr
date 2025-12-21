namespace AssignrImport

open System
open System.IO

module Program =
    let private splitNonInteractiveFlag (argv: string array) =
        let isFlag (arg: string) = arg.StartsWith("--non-interactive", StringComparison.OrdinalIgnoreCase)
        let flags, rest = Array.partition isFlag argv

        let valueFromFlag (flag: string) =
            let eq = flag.IndexOf('=')

            if eq < 0 then
                true
            else
                match flag.Substring(eq + 1).Trim().ToLowerInvariant() with
                | "false"
                | "0"
                | "no" -> false
                | _ -> true

        let nonInteractive =
            flags
            |> Array.tryLast
            |> Option.map valueFromFlag
            |> Option.defaultValue false

        nonInteractive, rest

    let rec private tryFindRoot dir maxDepth =
        if maxDepth <= 0 || String.IsNullOrWhiteSpace dir then
            None
        else
            let configPath = Path.Combine(dir, "assignr.config.yaml")
            let envExample = Path.Combine(dir, ".env.example")
            let solution = Path.Combine(dir, "AssignrImport.sln")
            let gitDir = Path.Combine(dir, ".git")

            if File.Exists configPath || File.Exists envExample || File.Exists solution || Directory.Exists gitDir then
                Some dir
            else
                let parent = Directory.GetParent dir

                if isNull parent then
                    None
                else
                    tryFindRoot parent.FullName (maxDepth - 1)

    let private resolveConfigFilePath () =
        match Environment.GetEnvironmentVariable "ASSIGNR_CONFIG_FILE" |> Option.ofObj with
        | Some path when not (String.IsNullOrWhiteSpace path) ->
            if Path.IsPathRooted path then
                path
            else
                Path.GetFullPath path
        | _ ->
            let start = Directory.GetCurrentDirectory()
            let root =
                tryFindRoot start 8
                |> Option.defaultValue start

            Path.Combine(root, "assignr.config.yaml")

    let private registerShutdownHooks (saveAction: unit -> unit) =
        let saveOnce reason =
            try
                saveAction ()
            with ex ->
                Log.error "Failed to save config during %s: %s" reason (ex.Message)

        AppDomain.CurrentDomain.ProcessExit.Add(fun _ -> saveOnce "process exit")

        let mutable cancelHandled = false
        Console.CancelKeyPress.Add(fun args ->
            if not cancelHandled then
                cancelHandled <- true
                Log.warn "Cancellation requested (Ctrl-C); saving inputs before exit."
                saveOnce "Ctrl-C"

            args.Cancel <- false)

    [<EntryPoint>]
    let main argv =
        let configFile = resolveConfigFilePath ()
        let userConfig = UserConfig.load configFile
        Log.info "Config file: %s" configFile
        registerShutdownHooks (fun () -> UserConfig.save userConfig)

        let exitCode =
            try
                let nonInteractive, forwardedArgs = splitNonInteractiveFlag argv
                let stdinInteractive = not Console.IsInputRedirected
                let useInteractive = not nonInteractive && stdinInteractive

                if useInteractive then
                    UserConfig.ensureExists userConfig
                    Log.info "Interactive mode enabled (use --non-interactive to disable prompts)."
                elif not stdinInteractive && not nonInteractive then
                    Log.info "Input is redirected; running in non-interactive mode."

                let getConfig key = UserConfig.tryGet userConfig key

                let getEnv key =
                    Environment.GetEnvironmentVariable key |> Option.ofObj

                let cli =
                    if useInteractive then
                        let resolver (request: Cli.MissingValueRequest) =
                            Interactive.promptMissing request
                            |> Option.map (fun result ->
                                if not result.UsedDefault then
                                    request.ConfigKey
                                    |> Option.iter (fun key ->
                                        UserConfig.remember userConfig key result.Value
                                        UserConfig.save userConfig)

                                result.Value)

                        Cli.parseWithResolver getConfig getEnv resolver forwardedArgs
                    else
                        Cli.parseWithSources getConfig getEnv forwardedArgs

                Log.info "CLI: %s" (Cli.toLogString cli)
                Pipeline.run cli
                0
            with ex ->
                Log.error "Fatal: %s" (ex.ToString())
                1

        UserConfig.save userConfig
        exitCode
