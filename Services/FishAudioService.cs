using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FishAudioStudio.Models;

namespace FishAudioStudio.Services;

/// <summary>
/// Exception dédiée aux erreurs retournées par l'API Fish Audio.
/// </summary>
public sealed class FishAudioException : Exception
{
    public int StatusCode { get; }

    public FishAudioException(string message, int statusCode = 0, Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }
}

/// <summary>
/// Client HTTP asynchrone pour l'API Text-to-Speech de Fish Audio (POST /v1/tts).
/// </summary>
public sealed class FishAudioService : IDisposable
{
    public const string EndpointUrl = "https://api.fish.audio/v1/tts";

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _httpClient;
    private readonly bool _ownsClient;

    public FishAudioService(HttpClient? httpClient = null)
    {
        _ownsClient = httpClient is null;
        _httpClient = httpClient ?? new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(3)
        };
    }

    /// <summary>
    /// Synthétise un texte en audio via l'API Fish Audio.
    /// </summary>
    /// <param name="apiKey">Clé API Fish Audio.</param>
    /// <param name="text">Texte à synthétiser (peut inclure des balises d'émotion comme [excited], [chuckle]).</param>
    /// <param name="referenceId">Identifiant de voix Fish Audio (optionnel).</param>
    /// <param name="format">Format de sortie ("wav" ou "mp3").</param>
    /// <param name="model">Modèle Fish Audio (par défaut "s2.1-pro-free").</param>
    /// <param name="cancellationToken">Jeton d'annulation.</param>
    /// <returns>Octets du fichier audio généré.</returns>
    public async Task<byte[]> SynthesizeAsync(
        string apiKey,
        string text,
        string? referenceId,
        string format = "wav",
        string model = AppConfig.DefaultFreeModel,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new FishAudioException("La clé API Fish Audio est requise. Veuillez la renseigner dans les paramètres.");
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new FishAudioException("Le texte à synthétiser ne peut pas être vide.");
        }

        var normalizedFormat = string.Equals(format, "mp3", StringComparison.OrdinalIgnoreCase) ? "mp3" : "wav";
        var effectiveModel = string.IsNullOrWhiteSpace(model) ? AppConfig.DefaultFreeModel : model.Trim();
        var cleanReferenceId = string.IsNullOrWhiteSpace(referenceId) ? null : referenceId.Trim();

        var payload = new TtsRequestPayload
        {
            Text = text.Trim(),
            ReferenceId = cleanReferenceId,
            Format = normalizedFormat,
            Model = effectiveModel
        };

        var json = JsonSerializer.Serialize(payload, SerializerOptions);

        using var request = new HttpRequestMessage(HttpMethod.Post, EndpointUrl);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        // L'API Fish Audio v1 lit également le modèle via l'en-tête HTTP "model"
        request.Headers.TryAddWithoutValidation("model", effectiveModel);
        request.Content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var status = (int)response.StatusCode;
            var message = string.IsNullOrWhiteSpace(errorBody)
                ? $"Erreur HTTP {status} ({response.ReasonPhrase}) lors de l'appel à Fish Audio."
                : $"Erreur Fish Audio ({status}) : {errorBody}";
            throw new FishAudioException(message, status);
        }

        var rawBytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
        return WavHeaderSanitizer.SanitizeIfNeeded(rawBytes);
    }

    public void Dispose()
    {
        if (_ownsClient)
        {
            _httpClient.Dispose();
        }
    }

    private sealed class TtsRequestPayload
    {
        [JsonPropertyName("text")]
        public string Text { get; set; } = string.Empty;

        [JsonPropertyName("reference_id")]
        public string? ReferenceId { get; set; }

        [JsonPropertyName("format")]
        public string Format { get; set; } = "wav";

        [JsonPropertyName("model")]
        public string Model { get; set; } = AppConfig.DefaultFreeModel;
    }
}
