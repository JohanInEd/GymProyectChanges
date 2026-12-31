using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GymSaaS.Domain.Common;
using Xunit;

namespace GymSaaS.IntegrationTests;

/// <summary>
/// Pruebas del logo personalizado del gimnasio: subida, validacion por magic bytes y tamano,
/// permisos por rol, consulta publica por codigo con cache ETag/304, eliminacion, aislamiento
/// entre gimnasios y garantia SQL de que las lecturas de perfil y codigo nunca leen los bytes.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class GymLogoTests
{
    private readonly ApiFixture _fixture;

    public GymLogoTests(ApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Uploading_a_logo_exposes_it_on_profile_gym_code_and_public_endpoint_with_etag_304()
    {
        using var gym = await _fixture.RegisterGymAsync("Logo Gym");
        var code = (await gym.GetAsync("/api/gym")).GetProperty("code").GetString()!;

        using var anon = _fixture.CreateAnonymousClient();
        var beforeValidate = await anon.GetFromJsonAsync<JsonElement>($"/api/gym-codes/{code}");
        Assert.True(beforeValidate.GetProperty("isValid").GetBoolean());
        Assert.Equal(JsonValueKind.Null, beforeValidate.GetProperty("logoUrl").ValueKind);

        var png = TrainingMedia.Png();
        using var uploadResponse = await gym.Client.PutAsync("/api/gym/logo", LogoForm(png, "logo.png", "image/png"));
        await uploadResponse.ShouldBeSuccessAsync("upload gym logo");
        var uploaded = await uploadResponse.ReadJsonAsync();
        var logoUrl = uploaded.GetProperty("logoUrl").GetString();
        Assert.False(string.IsNullOrWhiteSpace(logoUrl));
        Assert.StartsWith($"/api/gym-codes/{code}/logo?v=", logoUrl);

        // GET /api/gym y GET /api/gym-codes/{code} devuelven la URL sin tocar la columna Bytes.
        IReadOnlyList<string> executed;
        using (_fixture.Factory.Sql.Record())
        {
            var profile = await gym.GetAsync("/api/gym");
            Assert.Equal(logoUrl, profile.GetProperty("logoUrl").GetString());

            var afterValidate = await anon.GetFromJsonAsync<JsonElement>($"/api/gym-codes/{code}");
            Assert.Equal(logoUrl, afterValidate.GetProperty("logoUrl").GetString());

            executed = _fixture.Factory.Sql.Commands;
        }

        Assert.NotEmpty(executed);
        Assert.DoesNotContain(executed, sql => sql.Contains("\"Bytes\"", StringComparison.OrdinalIgnoreCase));

        // El endpoint publico entrega bytes, tipo, ETag y Cache-Control inmutable.
        using var getLogo = await anon.GetAsync(logoUrl);
        Assert.Equal(HttpStatusCode.OK, getLogo.StatusCode);
        Assert.Equal("image/png", getLogo.Content.Headers.ContentType?.MediaType);
        Assert.Equal(png, await getLogo.Content.ReadAsByteArrayAsync());
        Assert.NotNull(getLogo.Headers.ETag);
        Assert.Contains("immutable", getLogo.Headers.CacheControl?.ToString() ?? string.Empty);

        // Revalidacion con If-None-Match responde 304 sin cuerpo.
        using var revalidate = new HttpRequestMessage(HttpMethod.Get, logoUrl);
        revalidate.Headers.IfNoneMatch.Add(getLogo.Headers.ETag);
        using var notModified = await anon.SendAsync(revalidate);
        Assert.Equal(HttpStatusCode.NotModified, notModified.StatusCode);
    }

    [Fact]
    public async Task Replacing_and_deleting_a_logo_updates_the_hash_and_cleans_up_properly()
    {
        using var gym = await _fixture.RegisterGymAsync("Logo Replace");
        using var other = await _fixture.RegisterGymAsync("Logo Other");

        var code = (await gym.GetAsync("/api/gym")).GetProperty("code").GetString()!;
        var otherCode = (await other.GetAsync("/api/gym")).GetProperty("code").GetString()!;

        using var first = await gym.Client.PutAsync("/api/gym/logo", LogoForm(TrainingMedia.Png(), "a.png", "image/png"));
        var firstUrl = (await first.ReadJsonAsync()).GetProperty("logoUrl").GetString()!;

        using var second = await gym.Client.PutAsync("/api/gym/logo", LogoForm(TrainingMedia.Webp(), "b.webp", "image/webp"));
        var secondUrl = (await second.ReadJsonAsync()).GetProperty("logoUrl").GetString()!;
        Assert.NotEqual(firstUrl, secondUrl);

        using var otherUpload = await other.Client.PutAsync("/api/gym/logo", LogoForm(TrainingMedia.Png(), "o.png", "image/png"));
        await otherUpload.ShouldBeSuccessAsync("upload other gym logo");

        using var delete = await gym.TryDeleteAsync("/api/gym/logo");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        using var anon = _fixture.CreateAnonymousClient();
        using var gone = await anon.GetAsync($"/api/gym-codes/{code}/logo");
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);

        // El otro gimnasio conserva su logo intacto.
        using var otherStillThere = await anon.GetAsync($"/api/gym-codes/{otherCode}/logo");
        Assert.Equal(HttpStatusCode.OK, otherStillThere.StatusCode);
    }

    [Fact]
    public async Task Rejects_spoofed_bytes_svg_and_oversized_logos()
    {
        using var gym = await _fixture.RegisterGymAsync("Logo Validation");

        using var spoofed = await gym.Client.PutAsync(
            "/api/gym/logo",
            LogoForm(TrainingMedia.NotAnImage(), "fake.png", "image/png"));
        Assert.Equal(HttpStatusCode.BadRequest, spoofed.StatusCode);

        var svgBytes = System.Text.Encoding.UTF8.GetBytes("<svg xmlns='http://www.w3.org/2000/svg'></svg>");
        using var svg = await gym.Client.PutAsync("/api/gym/logo", LogoForm(svgBytes, "logo.svg", "image/svg+xml"));
        Assert.Equal(HttpStatusCode.BadRequest, svg.StatusCode);

        var tooBig = TrainingMedia.PngOfSize(GymLogoRules.MaxBytes + 1);
        using var oversized = await gym.Client.PutAsync("/api/gym/logo", LogoForm(tooBig, "big.png", "image/png"));
        Assert.Equal(HttpStatusCode.BadRequest, oversized.StatusCode);
    }

    [Fact]
    public async Task Only_owner_or_admin_can_upload_or_delete_a_gym_logo()
    {
        using var gym = await _fixture.RegisterGymAsync("Logo Roles");
        using var trainer = await TrainingFixtures.StaffClientAsync(_fixture, gym, "Trainer");
        using var reception = await TrainingFixtures.StaffClientAsync(_fixture, gym, "Reception");
        using var member = await TrainingFixtures.MemberClientAsync(_fixture, gym);

        Assert.Equal(HttpStatusCode.Forbidden, (await trainer.PutAsync("/api/gym/logo", LogoForm(TrainingMedia.Png(), "t.png", "image/png"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reception.PutAsync("/api/gym/logo", LogoForm(TrainingMedia.Png(), "r.png", "image/png"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.PutAsync("/api/gym/logo", LogoForm(TrainingMedia.Png(), "m.png", "image/png"))).StatusCode);

        Assert.Equal(HttpStatusCode.Forbidden, (await trainer.DeleteAsync("/api/gym/logo")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reception.DeleteAsync("/api/gym/logo")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await member.DeleteAsync("/api/gym/logo")).StatusCode);
    }

    private static MultipartFormDataContent LogoForm(byte[] bytes, string fileName, string contentType)
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        form.Add(fileContent, "file", fileName);
        return form;
    }
}
