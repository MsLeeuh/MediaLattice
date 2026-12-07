// ============================================================================
// File: Services/MediaMetadataService.cs
// Project: MediaLattice (Personal Media Library Management Web Application)
// Description: Dedicated metadata lookup service querying Open Library, OMDb,
//              MusicBrainz, RAWG, and the authenticated BoardGameGeek XML API2
//              with exact-match and popularity ranking for BGG results.
// ============================================================================

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MediaLattice.Services
{
    public class MediaMetadataService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;

        public MediaMetadataService(
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration)
        {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
        }

        /// <summary>
        /// Routes a metadata search query to the category-matched API and
        /// returns up to 5 candidate matches for the Add Media form.
        /// </summary>
        public async Task<object> LookupAsync(string category, string query)
        {
            var client = _httpClientFactory.CreateClient("MetadataApiClient");
            string rawQuery = query.Trim();
            string encoded = Uri.EscapeDataString(rawQuery);

            return category switch
            {
                "Books" => await LookupOpenLibraryAsync(client, encoded),
                "Movies & TV" => await LookupOmdbAsync(client, encoded),
                "Audio" => await LookupMusicBrainzAsync(client, encoded),
                "Video Games" => await LookupRawgAsync(client, encoded),
                "Board Games" => await LookupBoardGameGeekAsync(client, rawQuery, encoded),
                _ => Array.Empty<object>()
            };
        }

        // --- 1. Open Library Search (Books & Audiobooks) ---
        private async Task<object> LookupOpenLibraryAsync(HttpClient client, string encodedQuery)
        {
            string url = $"https://openlibrary.org/search.json?q={encodedQuery}&limit=5";
            string json = await client.GetStringAsync(url);
            using var doc = JsonDocument.Parse(json);

            var results = new List<object>();
            if (doc.RootElement.TryGetProperty("docs", out var docs))
            {
                foreach (var item in docs.EnumerateArray())
                {
                    string title = item.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
                    string author = item.TryGetProperty("author_name", out var a) && a.GetArrayLength() > 0
                        ? a[0].GetString() ?? ""
                        : "";
                    int? year = item.TryGetProperty("first_publish_year", out var y) && y.ValueKind == JsonValueKind.Number
                        ? y.GetInt32()
                        : null;
                    string isbn = item.TryGetProperty("isbn", out var i) && i.GetArrayLength() > 0
                        ? i[0].GetString() ?? ""
                        : "";
                    int? pages = item.TryGetProperty("number_of_pages_median", out var p) && p.ValueKind == JsonValueKind.Number
                        ? p.GetInt32()
                        : null;
                    string genre = item.TryGetProperty("subject", out var s) && s.GetArrayLength() > 0
                        ? s[0].GetString() ?? ""
                        : "";

                    string thumbnail = "";
                    if (item.TryGetProperty("cover_i", out var coverId) && coverId.ValueKind == JsonValueKind.Number)
                    {
                        thumbnail = $"https://covers.openlibrary.org/b/id/{coverId.GetInt64()}-L.jpg";
                    }

                    results.Add(new
                    {
                        title,
                        subtitle = string.IsNullOrWhiteSpace(author) ? $"{year}" : $"{author} ({year})",
                        author,
                        releaseYear = year,
                        isbn,
                        pageCount = pages,
                        genre,
                        thumbnailUrl = thumbnail
                    });
                }
            }

            return results;
        }

        // --- 2. OMDb Search (Movies & TV) ---
        private async Task<object> LookupOmdbAsync(HttpClient client, string encodedQuery)
        {
            string apiKey = (_configuration["ApiKeys:OmdbApiKey"] ?? "").Trim();
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return new
                {
                    error = "OMDb API key is not configured yet in appsettings.json (ApiKeys:OmdbApiKey)."
                };
            }

            string searchUrl = $"https://www.omdbapi.com/?apikey={apiKey}&s={encodedQuery}";
            using var searchResp = await client.GetAsync(searchUrl);
            string searchJson = await searchResp.Content.ReadAsStringAsync();

            if (!searchResp.IsSuccessStatusCode)
            {
                return new
                {
                    error = $"OMDb returned HTTP {(int)searchResp.StatusCode} ({searchResp.ReasonPhrase}). Verify your OmdbApiKey in appsettings.json."
                };
            }

            using var searchDoc = JsonDocument.Parse(searchJson);

            if (searchDoc.RootElement.TryGetProperty("Response", out var respFlag) &&
                respFlag.GetString()?.Equals("False", StringComparison.OrdinalIgnoreCase) == true)
            {
                string omdbErr = searchDoc.RootElement.TryGetProperty("Error", out var errProp)
                    ? errProp.GetString() ?? "No matches found."
                    : "No matches found.";
                return new { error = $"OMDb: {omdbErr}" };
            }

            var results = new List<object>();
            if (searchDoc.RootElement.TryGetProperty("Search", out var matches))
            {
                foreach (var match in matches.EnumerateArray().Take(5))
                {
                    string imdbId = match.TryGetProperty("imdbID", out var idProp) ? idProp.GetString() ?? "" : "";
                    if (string.IsNullOrWhiteSpace(imdbId)) continue;

                    string detailUrl = $"https://www.omdbapi.com/?apikey={apiKey}&i={imdbId}&plot=short";
                    string detailJson = await client.GetStringAsync(detailUrl);
                    using var detailDoc = JsonDocument.Parse(detailJson);
                    var root = detailDoc.RootElement;

                    string title = root.TryGetProperty("Title", out var t) ? t.GetString() ?? "" : "";
                    string yearStr = root.TryGetProperty("Year", out var y) ? y.GetString() ?? "" : "";
                    int.TryParse(new string(yearStr.Take(4).ToArray()), out int year);

                    string director = root.TryGetProperty("Director", out var d) ? d.GetString() ?? "" : "";
                    string actors = root.TryGetProperty("Actors", out var act) ? act.GetString() ?? "" : "";
                    string rated = root.TryGetProperty("Rated", out var r) ? r.GetString() ?? "" : "";
                    string genre = root.TryGetProperty("Genre", out var g) ? g.GetString() ?? "" : "";
                    string plot = root.TryGetProperty("Plot", out var pl) ? pl.GetString() ?? "" : "";
                    string poster = root.TryGetProperty("Poster", out var po) ? po.GetString() ?? "" : "";
                    if (poster == "N/A") poster = "";

                    string runtimeStr = root.TryGetProperty("Runtime", out var rt) ? rt.GetString() ?? "" : "";
                    int.TryParse(new string(runtimeStr.TakeWhile(char.IsDigit).ToArray()), out int runtime);

                    results.Add(new
                    {
                        title,
                        subtitle = $"{year} • Dir: {(director == "N/A" ? "TV Series" : director)}",
                        director = director == "N/A" ? "" : director,
                        castMembers = actors == "N/A" ? "" : actors,
                        contentRating = rated == "N/A" ? "" : rated,
                        runtimeMinutes = runtime > 0 ? (int?)runtime : null,
                        genre = genre == "N/A" ? "" : genre,
                        releaseYear = year > 0 ? (int?)year : null,
                        synopsis = plot == "N/A" ? "" : plot,
                        thumbnailUrl = poster
                    });
                }
            }

            return results;
        }

        // --- 3. MusicBrainz + Cover Art Archive Search (Audio) ---
        private async Task<object> LookupMusicBrainzAsync(HttpClient client, string encodedQuery)
        {
            string url = $"https://musicbrainz.org/ws/2/release/?query={encodedQuery}&limit=5&fmt=json";
            string json = await client.GetStringAsync(url);
            using var doc = JsonDocument.Parse(json);

            var results = new List<object>();
            if (doc.RootElement.TryGetProperty("releases", out var releases))
            {
                foreach (var rel in releases.EnumerateArray())
                {
                    string mbid = rel.TryGetProperty("id", out var idProp) ? idProp.GetString() ?? "" : "";
                    string title = rel.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
                    string dateStr = rel.TryGetProperty("date", out var d) ? d.GetString() ?? "" : "";
                    int.TryParse(new string(dateStr.Take(4).ToArray()), out int year);

                    string artist = "";
                    if (rel.TryGetProperty("artist-credit", out var credits) && credits.GetArrayLength() > 0)
                    {
                        artist = credits[0].TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                    }

                    string label = "";
                    if (rel.TryGetProperty("label-info", out var labels) && labels.GetArrayLength() > 0 &&
                        labels[0].TryGetProperty("label", out var lblObj) &&
                        lblObj.ValueKind == JsonValueKind.Object)
                    {
                        label = lblObj.TryGetProperty("name", out var ln) ? ln.GetString() ?? "" : "";
                    }

                    int? trackCount = rel.TryGetProperty("track-count", out var tc) && tc.ValueKind == JsonValueKind.Number
                        ? tc.GetInt32()
                        : null;

                    string coverUrl = string.IsNullOrWhiteSpace(mbid)
                        ? ""
                        : $"https://coverartarchive.org/release/{mbid}/front-250";

                    results.Add(new
                    {
                        title,
                        subtitle = $"{artist} {(year > 0 ? $"({year})" : "")}",
                        artist,
                        recordLabel = label,
                        trackCount,
                        releaseYear = year > 0 ? (int?)year : null,
                        thumbnailUrl = coverUrl
                    });
                }
            }

            return results;
        }

        // --- 4. RAWG Video Game Search (Video Games) ---
        private async Task<object> LookupRawgAsync(HttpClient client, string encodedQuery)
        {
            string apiKey = (_configuration["ApiKeys:RawgApiKey"] ?? "").Trim();
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return new
                {
                    error = "RAWG API key is not configured yet in appsettings.json (ApiKeys:RawgApiKey)."
                };
            }

            string url = $"https://api.rawg.io/api/games?key={apiKey}&search={encodedQuery}&page_size=5";
            string json = await client.GetStringAsync(url);
            using var doc = JsonDocument.Parse(json);

            var results = new List<object>();
            if (doc.RootElement.TryGetProperty("results", out var games))
            {
                foreach (var game in games.EnumerateArray())
                {
                    int gameId = game.TryGetProperty("id", out var idProp) && idProp.ValueKind == JsonValueKind.Number
                        ? idProp.GetInt32()
                        : 0;
                    string title = game.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                    string released = game.TryGetProperty("released", out var rel) ? rel.GetString() ?? "" : "";
                    int.TryParse(new string(released.Take(4).ToArray()), out int year);
                    string image = game.TryGetProperty("background_image", out var img) ? img.GetString() ?? "" : "";

                    string genre = "";
                    if (game.TryGetProperty("genres", out var genres) && genres.GetArrayLength() > 0)
                    {
                        genre = genres[0].TryGetProperty("name", out var gn) ? gn.GetString() ?? "" : "";
                    }

                    string esrb = "";
                    if (game.TryGetProperty("esrb_rating", out var esrbObj) && esrbObj.ValueKind == JsonValueKind.Object)
                    {
                        esrb = esrbObj.TryGetProperty("name", out var en) ? en.GetString() ?? "" : "";
                    }

                    string developer = "";
                    string synopsis = "";

                    if (gameId > 0)
                    {
                        try
                        {
                            string detailUrl = $"https://api.rawg.io/api/games/{gameId}?key={apiKey}";
                            string detailJson = await client.GetStringAsync(detailUrl);
                            using var detailDoc = JsonDocument.Parse(detailJson);
                            var detailRoot = detailDoc.RootElement;

                            if (detailRoot.TryGetProperty("developers", out var devs) && devs.GetArrayLength() > 0)
                            {
                                developer = devs[0].TryGetProperty("name", out var dn) ? dn.GetString() ?? "" : "";
                            }
                            else if (detailRoot.TryGetProperty("publishers", out var pubs) && pubs.GetArrayLength() > 0)
                            {
                                developer = pubs[0].TryGetProperty("name", out var pn) ? pn.GetString() ?? "" : "";
                            }

                            string rawDesc = detailRoot.TryGetProperty("description_raw", out var dr)
                                ? dr.GetString() ?? ""
                                : (detailRoot.TryGetProperty("description", out var dh) ? dh.GetString() ?? "" : "");

                            if (!string.IsNullOrWhiteSpace(rawDesc))
                            {
                                string cleaned = Regex.Replace(rawDesc, "<.*?>", " ").Trim();
                                cleaned = Regex.Replace(cleaned, @"\s+", " ");
                                synopsis = cleaned.Length > 450 ? cleaned.Substring(0, 450) + "..." : cleaned;
                            }
                        }
                        catch
                        {
                            // Keep base search fields if detail lookup fails
                        }
                    }

                    results.Add(new
                    {
                        title,
                        subtitle = !string.IsNullOrWhiteSpace(developer)
                            ? $"{developer} {(year > 0 ? $"({year})" : "")}"
                            : (year > 0 ? $"Released {year}" : "Video Game"),
                        developer,
                        genre,
                        esrbRating = esrb,
                        releaseYear = year > 0 ? (int?)year : null,
                        synopsis,
                        thumbnailUrl = image
                    });
                }
            }

            return results;
        }

        // --- 5. Authenticated BoardGameGeek XML API2 Search (Board Games) ---
        private async Task<object> LookupBoardGameGeekAsync(HttpClient client, string rawQuery, string encodedQuery)
        {
            string bggToken = (_configuration["ApiKeys:BggApiToken"] ?? "").Trim();
            if (string.IsNullOrWhiteSpace(bggToken))
            {
                return new
                {
                    error = "BGG API token is not configured in appsettings.json (ApiKeys:BggApiToken)."
                };
            }

            // 1. Run an exact search AND a broad search so popular base games aren't buried
            //    behind alphabetical fan expansions. (MUST omit 'www.' from boardgamegeek.com)
            var candidateIds = new List<string>();

            string exactUrl = $"https://boardgamegeek.com/xmlapi2/search?query={encodedQuery}&type=boardgame&exact=1";
            using (var exactReq = new HttpRequestMessage(HttpMethod.Get, exactUrl))
            {
                exactReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bggToken);
                using var exactResp = await client.SendAsync(exactReq);
                if (exactResp.IsSuccessStatusCode)
                {
                    var exactDoc = XDocument.Parse(await exactResp.Content.ReadAsStringAsync());
                    candidateIds.AddRange(
                        exactDoc.Descendants("item")
                            .Select(i => i.Attribute("id")?.Value)
                            .Where(id => !string.IsNullOrWhiteSpace(id))!);
                }
            }

            string broadUrl = $"https://boardgamegeek.com/xmlapi2/search?query={encodedQuery}&type=boardgame";
            using (var broadReq = new HttpRequestMessage(HttpMethod.Get, broadUrl))
            {
                broadReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bggToken);
                using var broadResp = await client.SendAsync(broadReq);
                if (!broadResp.IsSuccessStatusCode)
                {
                    return new
                    {
                        error = $"BoardGameGeek search returned HTTP {(int)broadResp.StatusCode} ({broadResp.ReasonPhrase})."
                    };
                }

                var broadDoc = XDocument.Parse(await broadResp.Content.ReadAsStringAsync());
                var broadItems = broadDoc.Descendants("item")
                    .Select(i => new
                    {
                        Id = i.Attribute("id")?.Value ?? "",
                        Name = i.Element("name")?.Attribute("value")?.Value ?? ""
                    })
                    .Where(x => !string.IsNullOrWhiteSpace(x.Id))
                    .OrderByDescending(x => x.Name.Equals(rawQuery, StringComparison.OrdinalIgnoreCase))
                    .ThenByDescending(x => x.Name.StartsWith(rawQuery, StringComparison.OrdinalIgnoreCase))
                    .ThenBy(x => x.Name.Contains("fan expansion", StringComparison.OrdinalIgnoreCase))
                    .ThenBy(x => x.Name.Length)
                    .Select(x => x.Id);

                candidateIds.AddRange(broadItems);
            }

            var distinctIds = candidateIds.Distinct().Take(20).ToList();
            if (!distinctIds.Any())
            {
                return Array.Empty<object>();
            }

            // 2. Fetch full details with stats=1 so we can rank by real BGG ownership/popularity
            string thingUrl = $"https://boardgamegeek.com/xmlapi2/thing?id={string.Join(",", distinctIds)}&stats=1";
            using var thingRequest = new HttpRequestMessage(HttpMethod.Get, thingUrl);
            thingRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bggToken);

            using var thingResp = await client.SendAsync(thingRequest);
            if (!thingResp.IsSuccessStatusCode)
            {
                return new
                {
                    error = $"BoardGameGeek detail lookup returned HTTP {(int)thingResp.StatusCode} ({thingResp.ReasonPhrase})."
                };
            }

            string thingXml = await thingResp.Content.ReadAsStringAsync();
            var thingDoc = XDocument.Parse(thingXml);

            var rankedCandidates = thingDoc.Descendants("item")
                .Select(item =>
                {
                    string title = item.Elements("name")
                        .FirstOrDefault(n => n.Attribute("type")?.Value == "primary")
                        ?.Attribute("value")?.Value ?? "";

                    string thingType = item.Attribute("type")?.Value ?? "boardgame";
                    int.TryParse(
                        item.Element("statistics")?.Element("ratings")?.Element("owned")?.Attribute("value")?.Value,
                        out int ownedCount);

                    return new
                    {
                        Element = item,
                        Title = title,
                        IsExpansion = thingType.Equals("boardgameexpansion", StringComparison.OrdinalIgnoreCase),
                        IsExact = title.Equals(rawQuery, StringComparison.OrdinalIgnoreCase),
                        StartsWithQuery = title.StartsWith(rawQuery, StringComparison.OrdinalIgnoreCase),
                        OwnedCount = ownedCount
                    };
                })
                .Where(x => !string.IsNullOrWhiteSpace(x.Title))
                .OrderByDescending(x => x.IsExact && !x.IsExpansion)
                .ThenByDescending(x => !x.IsExpansion)
                .ThenByDescending(x => x.StartsWithQuery)
                .ThenByDescending(x => x.OwnedCount)
                .Take(5)
                .ToList();

            var results = new List<object>();
            foreach (var entry in rankedCandidates)
            {
                var item = entry.Element;
                string title = entry.Title;

                string yearStr = item.Element("yearpublished")?.Attribute("value")?.Value ?? "";
                int.TryParse(yearStr, out int year);

                string minP = item.Element("minplayers")?.Attribute("value")?.Value ?? "";
                string maxP = item.Element("maxplayers")?.Attribute("value")?.Value ?? "";
                string players = (!string.IsNullOrWhiteSpace(minP) && !string.IsNullOrWhiteSpace(maxP))
                    ? (minP == maxP ? $"{minP} Players" : $"{minP}-{maxP} Players")
                    : (!string.IsNullOrWhiteSpace(minP) ? $"{minP}+ Players" : "");

                string playTime = item.Element("playingtime")?.Attribute("value")?.Value ?? "";
                if (playTime == "0") playTime = "";

                string imageUrl = item.Element("image")?.Value ?? item.Element("thumbnail")?.Value ?? "";

                string publisher = item.Elements("link")
                    .FirstOrDefault(l => l.Attribute("type")?.Value == "boardgamepublisher")
                    ?.Attribute("value")?.Value ?? "";

                string genre = item.Elements("link")
                    .FirstOrDefault(l => l.Attribute("type")?.Value == "boardgamecategory")
                    ?.Attribute("value")?.Value ?? "";

                string rawDesc = item.Element("description")?.Value ?? "";
                string cleanedDesc = WebUtility.HtmlDecode(rawDesc);
                cleanedDesc = Regex.Replace(cleanedDesc, "<.*?>", " ").Trim();
                cleanedDesc = Regex.Replace(cleanedDesc, @"\s+", " ");
                if (cleanedDesc.Length > 450)
                {
                    cleanedDesc = cleanedDesc.Substring(0, 450) + "...";
                }

                string subtitle = !string.IsNullOrWhiteSpace(publisher)
                    ? $"{publisher} {(year > 0 ? $"({year})" : "")}"
                    : (year > 0 ? $"Board Game ({year})" : "Board Game");

                results.Add(new
                {
                    title,
                    subtitle,
                    boardGamePublisher = publisher,
                    playerCount = players,
                    playTimeMinutes = playTime,
                    genre,
                    releaseYear = year > 0 ? (int?)year : null,
                    synopsis = cleanedDesc,
                    thumbnailUrl = imageUrl
                });
            }

            return results;
        }
    }
}