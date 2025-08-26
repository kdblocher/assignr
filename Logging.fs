namespace AssignrImport

open System

module Log =
    let private ts () = DateTime.Now.ToString("HH:mm:ss.fff")

    let info fmt =
        Printf.kprintf (fun s -> printfn "[%s] %s" (ts ()) s) fmt

    let warn fmt =
        Printf.kprintf (fun s -> eprintfn "[%s] WARN: %s" (ts ()) s) fmt

    let error fmt =
        Printf.kprintf (fun s -> eprintfn "[%s] ERROR: %s" (ts ()) s) fmt
