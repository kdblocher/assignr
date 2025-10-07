namespace AssignrImport

open System
open System.Text.RegularExpressions
open AssignrImport.Util

module VenueMatch =
    type Resolver = string -> string option

    let private norm (s: string) =
        if isNull s then "" else s.Trim().ToLowerInvariant()

    let private tokens (s: string) =
        let clean = Regex.Replace(s, "[^a-z0-9 ]+", " ") |> norm
        clean.Split(' ', StringSplitOptions.RemoveEmptyEntries) |> Set.ofArray

    let private jaccard (a: Set<string>) (b: Set<string>) =
        if Set.isEmpty a && Set.isEmpty b then
            1.0
        else
            let inter = Set.intersect a b |> Set.count |> float
            let union = Set.union a b |> Set.count |> float
            if union = 0.0 then 0.0 else inter / union

    /// Build a resolver that maps raw venue text -> Some canonical Assignr venue name (or None)
    let mkResolver (venues: (int * string) list) (threshold: float) : Resolver =
        // Precompute to avoid re-tokenizing for every row
        let items = venues |> List.map (fun (id, name) -> name, tokens name)

        fun (raw: string) ->
            if String.IsNullOrWhiteSpace raw then
                None
            else
                // Exact (case-insensitive)
                match venues |> List.tryFind (fun (_, name) -> eqi name raw) with
                | Some(_, name) -> Some name
                | None ->
                    let ts = tokens raw

                    items
                    |> List.map (fun (name, tkns) -> jaccard ts tkns, name)
                    |> List.sortByDescending fst
                    |> List.tryHead
                    |> Option.bind (fun (score, best) -> if score >= threshold then Some best else None)
