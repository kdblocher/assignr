namespace AssignrImport

open System
open System.Net.Http
open System.Net.Http.Headers
open System.Text
open System.Text.Json
open System.Threading.Tasks
open AssignrImport.Log

module Http =
    let jsonOptions =
        let o = JsonSerializerOptions(PropertyNameCaseInsensitive = true)
        o

    let getToken (clientId: string) (clientSecret: string) =
        task {
            use http = new HttpClient()
            http.DefaultRequestHeaders.Accept.Clear()
            http.DefaultRequestHeaders.Accept.Add(MediaTypeWithQualityHeaderValue("application/json"))

            use form =
                new FormUrlEncodedContent(
                    [ "client_id", clientId
                      "client_secret", clientSecret
                      "scope", "read write"
                      "grant_type", "client_credentials" ]
                    |> dict
                )

            use! resp = http.PostAsync("https://app.assignr.com/oauth/token", form)
            let! body = resp.Content.ReadAsStringAsync()

            if not resp.IsSuccessStatusCode then
                Log.error "Token error %d: %s" (int resp.StatusCode) body
                failwith "OAuth token failure"

            let doc = JsonDocument.Parse(body).RootElement
            return
                doc.GetProperty("access_token").GetString()
                |> Option.ofObj
                |> Option.defaultWith (fun () -> failwith "OAuth token response has no access_token")
        }

    let mkClient (token: string) =
        let c = new HttpClient(BaseAddress = Uri "https://api.assignr.com/api/v2/")
        c.DefaultRequestHeaders.Authorization <- AuthenticationHeaderValue("Bearer", token)
        c.DefaultRequestHeaders.Accept.Clear()
        c.DefaultRequestHeaders.Accept.Add(MediaTypeWithQualityHeaderValue("application/json"))
        c.DefaultRequestHeaders.Accept.Add(MediaTypeWithQualityHeaderValue("application/vnd.assignr.v2.hal+json"))
        c

    let getJson (http: HttpClient) (url: string) =
        task {
            let abs =
                if url.StartsWith("http") then
                    url
                else
                    match Option.ofObj http.BaseAddress with
                    | Some baseAddress -> baseAddress.ToString().TrimEnd('/') + "/" + url.TrimStart('/')
                    | None -> failwithf "Relative URL %s needs an HttpClient with a BaseAddress" url

            Log.info "GET %s" abs
            use! resp = http.GetAsync(abs)
            let! txt = resp.Content.ReadAsStringAsync()

            if not resp.IsSuccessStatusCode then
                Log.error "GET %s failed %d: %s" abs (int resp.StatusCode) txt
                failwithf "GET failed %d" (int resp.StatusCode)

            return JsonDocument.Parse(txt)
        }

    let def_post = "application/vnd.assignr.v2.hal+json"

    let postJson (http: HttpClient) (relUrl: string) (payload: string) =
        task {
            Log.info "POST %s\nPayload: %s" relUrl payload
            use content = new StringContent(payload, Encoding.UTF8, def_post)
            use! resp = http.PostAsync(relUrl, content)
            let! body = resp.Content.ReadAsStringAsync()

            if not resp.IsSuccessStatusCode then
                Log.error
                    "POST %s failed %d: %s"
                    relUrl
                    (int resp.StatusCode)
                    (if body.Length > 800 then
                         body.Substring(0, 800) + "..."
                     else
                         body)

                failwithf "POST failed %d" (int resp.StatusCode)

            return body
        }

    let putJson (http: HttpClient) (relUrl: string) (payload: string) =
        task {
            Log.info "PUT %s\nPayload: %s" relUrl payload

            use content =
                new StringContent(payload, System.Text.Encoding.UTF8, "application/json")

            use! resp = http.PutAsync(relUrl, content)
            let! body = resp.Content.ReadAsStringAsync()

            if not resp.IsSuccessStatusCode then
                Log.error
                    "PUT %s failed %d: %s"
                    relUrl
                    (int resp.StatusCode)
                    (if body.Length > 800 then body[..800] + "..." else body)

                failwithf "PUT failed %d" (int resp.StatusCode)

            return body
        }
