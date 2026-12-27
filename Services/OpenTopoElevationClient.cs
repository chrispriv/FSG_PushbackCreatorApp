using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;

namespace FSG_PushbackCreator.Services;

/// <summary>Terrain elevation from the public OpenTopoData API. No API key.</summary>
public static class OpenTopoElevationClient
{
	static readonly HttpClient Http = CreateClient();
	static readonly JsonSerializerOptions JsonOptions = new()
	{
		PropertyNameCaseInsensitive = true
	};

	static HttpClient CreateClient()
	{
		var http = new HttpClient
		{
			Timeout = TimeSpan.FromSeconds(15)
		};
		http.DefaultRequestHeaders.UserAgent.ParseAdd(
			"PushbackCreatorApp/3.0 (https://github.com/chrispriv/FSG_PushbackCreatorApp)");
		http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
		return http;
	}

	public static async Task<double> GetMetresAsync(double latitude, double longitude, CancellationToken cancellationToken = default)
	{
		var lat = latitude.ToString("0.######", CultureInfo.InvariantCulture);
		var lon = longitude.ToString("0.######", CultureInfo.InvariantCulture);
		var url = $"https://api.opentopodata.org/v1/srtm30m,mapzen?locations={lat},{lon}";
		using var response = await Http.GetAsync(url, cancellationToken);
		var body = await response.Content.ReadAsStringAsync(cancellationToken);
		if (!response.IsSuccessStatusCode)
			throw new InvalidOperationException(ReadError(body) ?? $"Elevation lookup failed ({(int)response.StatusCode}).");

		var parsed = JsonSerializer.Deserialize<ElevationResponse>(body, JsonOptions);
		if (parsed is null || !string.Equals(parsed.Status, "OK", StringComparison.OrdinalIgnoreCase))
			throw new InvalidOperationException(parsed?.Error ?? "Elevation lookup failed.");

		var elevation = parsed.Results?.FirstOrDefault()?.Elevation;
		if (elevation is null)
			throw new InvalidOperationException("No elevation is available for this position.");

		return elevation.Value;
	}

	static string? ReadError(string body)
	{
		try
		{
			var parsed = JsonSerializer.Deserialize<ElevationResponse>(body, JsonOptions);
			return string.IsNullOrWhiteSpace(parsed?.Error) ? null : parsed.Error;
		}
		catch (JsonException)
		{
			return null;
		}
	}

	sealed class ElevationResponse
	{
		public string? Status { get; set; }
		public string? Error { get; set; }
		public List<ElevationHit>? Results { get; set; }
	}

	sealed class ElevationHit
	{
		public double? Elevation { get; set; }
	}
}
