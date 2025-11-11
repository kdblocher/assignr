namespace AssignrImport

module Program =
    [<EntryPoint>]
    let main argv =
        try
            let cli = Cli.parse argv
            Log.info "CLI: %s" (Cli.toLogString cli)
            Pipeline.run cli
            0
        with ex ->
            Log.error "Fatal: %s" (ex.ToString())
            1
