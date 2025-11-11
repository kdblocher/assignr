namespace AssignrImport

open System
open AssignrImport.Util

module VenueMatch =
    type Resolver = string -> string option

    let private norm (s: string) =
        if isNull s then "" else s.Trim().ToLowerInvariant()

    let private levenshtein (a: string) (b: string) =
        let m = if isNull a then 0 else a.Length
        let n = if isNull b then 0 else b.Length

        if m = 0 then
            n
        elif n = 0 then
            m
        else
            let prev = Array.init (n + 1) id
            let curr = Array.zeroCreate (n + 1)
            let a' = if isNull a then "" else a
            let b' = if isNull b then "" else b

            for i in 1 .. m do
                curr.[0] <- i

                for j in 1 .. n do
                    let cost = if a'.[i - 1] = b'.[j - 1] then 0 else 1
                    let deletion = prev.[j] + 1
                    let insertion = curr.[j - 1] + 1
                    let substitution = prev.[j - 1] + cost
                    curr.[j] <- min deletion (min insertion substitution)

                Array.blit curr 0 prev 0 (n + 1)

            prev.[n]

    let private similarity (a: string) (b: string) =
        let aNorm = norm a
        let bNorm = norm b

        if String.IsNullOrWhiteSpace aNorm && String.IsNullOrWhiteSpace bNorm then
            1.0
        else
            let maxLen = max aNorm.Length bNorm.Length |> float

            if maxLen = 0.0 then
                1.0
            else
                let dist = levenshtein aNorm bNorm |> float
                1.0 - (dist / maxLen)

    /// Build a resolver that maps raw venue text -> Some canonical Assignr venue name (or None)
    let mkResolver (venues: (int * string) list) (threshold: float) : Resolver =
        // Precompute normalized names
        let items = venues |> List.map (fun (_, name) -> name, norm name)

        fun (raw: string) ->
            if String.IsNullOrWhiteSpace raw then
                None
            else
                // Exact (case-insensitive)
                match venues |> List.tryFind (fun (_, name) -> eqi name raw) with
                | Some(_, name) -> Some name
                | None ->
                    let rawNorm = norm raw

                    items
                    |> List.map (fun (name, canon) -> similarity rawNorm canon, name)
                    |> List.sortByDescending fst
                    |> List.tryHead
                    |> Option.bind (fun (score, best) -> if score >= threshold then Some best else None)
