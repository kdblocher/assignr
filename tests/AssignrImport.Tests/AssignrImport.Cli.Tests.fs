module AssignrImport.Tests.CliTests

open Expecto
open AssignrImport
open AssignrImport.Cli
open AssignrImport.Ports

let private baseArgs =
    [| "--site-id=1"
       "--league=Premier"
       "--import=games.csv"
       "--import-kind=gotsport"
       "--export-kind=assignr-csv"
       "--client-id=my-client-id"
       "--client-secret=my-secret" |]

let private withEnv name value (f: unit -> 'a) =
    let prev = System.Environment.GetEnvironmentVariable name
    System.Environment.SetEnvironmentVariable(name, value)

    try
        f ()
    finally
        System.Environment.SetEnvironmentVariable(name, prev)

let private cliTests =
    testList
        "Cli.parse"
        [ testCase "parses minimal args with defaults" (fun _ ->
              let cli = Cli.parse baseArgs
              Expect.equal cli.siteId "1" "site"
              Expect.equal cli.tzId "America/Chicago" "default tz"
              Expect.equal cli.assignments AssignMode.AssignNone "default assignments"
              Expect.isTrue cli.dryRun "dry-run default"
              Expect.equal cli.importKind ImportKind.GotSport "import kind"
              Expect.equal cli.exportKind ExportKind.AssignrCsvExport "export kind"
              Expect.equal cli.clientId "my-client-id" "client id")
          testCase "env fallback when arg missing" (fun _ ->
              withEnv "ASSIGNR_CLIENT_ID" "env-client" (fun () ->
                  withEnv "ASSIGNR_CLIENT_SECRET" "env-secret" (fun () ->
                      let args = baseArgs |> Array.filter (fun a -> not (a.StartsWith "--client"))
                      let cli = Cli.parse args
                      Expect.equal cli.clientId "env-client" "client from env"
                      Expect.equal cli.clientSecret "env-secret" "secret from env")))
          testCase "requires my-name when assignments=me" (fun _ ->
              let args = Array.append baseArgs [| "--assignments=me"; "--my-name=Casey" |]
              let cli = Cli.parse args
              Expect.equal cli.assignments AssignMode.AssignMe "assign me"
              Expect.equal cli.myName (Some "Casey") "my name captured")
          testCase "masks secrets in log string" (fun _ ->
              let cli = Cli.parse baseArgs
              let log = Cli.toLogString cli
              Expect.stringContains log "my********id" "client masked"
              Expect.stringContains log "my*****et" "secret masked") ]

[<Tests>]
let tests = cliTests
