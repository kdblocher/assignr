namespace AssignrImport

open System
open System.Collections.Generic
open System.IO
open YamlDotNet.Serialization

module UserConfig =

    type Store =
        { Path: string
          Values: Dictionary<string, string>
          mutable Dirty: bool }

    let private serializer =
        SerializerBuilder().WithIndentedSequences().ConfigureDefaultValuesHandling(DefaultValuesHandling.OmitNull).Build()

    let private deserializer = DeserializerBuilder().IgnoreUnmatchedProperties().Build()

    let private normalizeValue (value: obj) =
        match value with
        | null -> None
        | :? string as s -> Some s
        | :? bool as b -> Some(if b then "true" else "false")
        | :? int64 as i -> Some(string i)
        | :? int as i -> Some(string i)
        | :? double as d -> Some(d.ToString(System.Globalization.CultureInfo.InvariantCulture))
        | :? single as s -> Some(s.ToString(System.Globalization.CultureInfo.InvariantCulture))
        | other -> Some(other.ToString())

    let load path =
        let dict = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)

        if File.Exists path then
            use reader = File.OpenText path

            try
                let raw =
                    deserializer.Deserialize(reader, typeof<IDictionary<string, obj>>) :?> IDictionary<string, obj>

                if not (isNull raw) then
                    for kv in raw do
                        match normalizeValue kv.Value with
                        | Some value -> dict[kv.Key] <- value
                        | None -> ()
            with _ ->
                () // Treat malformed files as empty; prompts will refill.

        { Path = path
          Values = dict
          Dirty = false }

    let ensureExists (store: Store) =
        if not (File.Exists store.Path) then
            let dir = Path.GetDirectoryName store.Path

            if not (String.IsNullOrEmpty dir) then
                Directory.CreateDirectory dir |> ignore

            File.WriteAllText(store.Path, "# Assignr Import config\n")

    let tryGet (store: Store) key =
        match store.Values.TryGetValue key with
        | true, value -> Some value
        | _ -> None

    let remember (store: Store) key value =
        if String.IsNullOrWhiteSpace key then
            ()
        else
            store.Values[key] <- value
            store.Dirty <- true

    let save (store: Store) =
        if not store.Dirty then
            ()
        else
            let dir = Path.GetDirectoryName store.Path

            if not (String.IsNullOrEmpty dir) then
                Directory.CreateDirectory dir |> ignore

            let ordered = Dictionary<string, string>()

            store.Values
            |> Seq.sortBy (fun kv -> kv.Key)
            |> Seq.iter (fun kv -> ordered[kv.Key] <- kv.Value)

            use writer = new StreamWriter(store.Path)
            serializer.Serialize(writer, ordered :> IDictionary<string, string>)
            store.Dirty <- false
