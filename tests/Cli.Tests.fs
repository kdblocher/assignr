module AssignrImport.Tests.CliTests

open Expecto
open AssignrImport
open AssignrImport.Ports

let private baseArgs =
    [| "--site-id=1"
       "--league=Premier"
       "--import=games.csv"
       "--import-kind=gotsport"
       "--export-kind=assignr-csv"
       "--client-id=my-client-id"
       "--client-secret=my-secret" |]

let private parseWith config env args =
    let configLookup key = Map.tryFind key config
    let envLookup key = Map.tryFind key env
    Cli.parseWithSources configLookup envLookup args

let private cliTests =
    testList
        "Cli.parse"
        [ testCase "parses minimal args with defaults" (fun _ ->
              let cli = parseWith Map.empty Map.empty baseArgs
              Expect.equal cli.siteId "1" "site"
              Expect.equal cli.tzId "America/Chicago" "default tz"
              Expect.equal cli.assignments AssignMode.AssignNone "default assignments"
              Expect.isTrue cli.dryRun "dry-run default"
              Expect.equal cli.importKind ImportKind.GotSport "import kind"
              Expect.equal cli.exportKind ExportKind.AssignrCsvExport "export kind"
              Expect.equal cli.clientId "my-client-id" "client id")
          testCase "env fallback when arg missing" (fun _ ->
              let env =
                  Map.ofList [ "ASSIGNR_CLIENT_ID", "env-client"; "ASSIGNR_CLIENT_SECRET", "env-secret" ]

              let args = baseArgs |> Array.filter (fun a -> not (a.StartsWith "--client"))
              let cli = parseWith Map.empty env args
              Expect.equal cli.clientId "env-client" "client from env"
              Expect.equal cli.clientSecret "env-secret" "secret from env")
          testCase "requires my-name when assignments=me" (fun _ ->
              let args = Array.append baseArgs [| "--assignments=me"; "--my-name=Casey" |]
              let cli = parseWith Map.empty Map.empty args
              Expect.equal cli.assignments AssignMode.AssignMe "assign me"
              Expect.equal cli.myName (Some "Casey") "my name captured")
          testCase "falls back to config file values" (fun _ ->
              let config =
                  Map.ofList [ "siteId", "42"; "league", "IHSA"; "importPath", "config.csv"; "importKind", "arbiter"; "exportKind", "assignr-api" ]

              let args =
                  [| "--client-id=cli"; "--client-secret=sec" |]

              let cli = parseWith config Map.empty args
              Expect.equal cli.siteId "42" "site from config"
              Expect.equal cli.league "IHSA" "league from config"
              Expect.equal cli.importKind ImportKind.Arbiter "kind from config"
              Expect.equal cli.importPath "config.csv" "import path from config")
          testCase "masks secrets in log string" (fun _ ->
              let cli = parseWith Map.empty Map.empty baseArgs
              let log = Cli.toLogString cli
              Expect.stringContains log "my********id" "client masked"
              Expect.stringContains log "my*****et" "secret masked") ]

[<Tests>]
let tests = cliTests
