namespace AssignrImport

open AssignrImport.Cli
open AssignrImport.Pipeline
open AssignrImport.Log

module Program =
    [<EntryPoint>]
    let main argv =
        try
            let cli = Cli.parse argv
            Log.info "CLI: %s" (Cli.toLogString cli)

            Log.info
                "assignments=%A dryRun=%b my='%s' import-kind=%s"
                cli.assignments
                cli.dryRun
                cli.myName
                cli.importKind

            Pipeline.run cli
            0
        with ex ->
            Log.error "Fatal: %s" (ex.ToString())
            1
