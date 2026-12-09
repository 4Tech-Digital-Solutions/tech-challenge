using System.Net;
using Microsoft.EntityFrameworkCore;

namespace Desafio.Api.Tests;

[Collection(ColecaoDaApi.Nome)]
public class BeneficiariosCadastroTests(ApiFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.LimparAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Cadastro_persiste_e_ignora_campos_definidos_pelo_cliente()
    {
        var idForjado = Guid.NewGuid();
        var antes = DateTime.UtcNow;
        var resposta = await fixture.Client.PostAsync("/beneficiarios", Http.Json(new {
            nome_completo = "Maria da Silva", cpf = "52998224725", data_nascimento = "1990-05-12",
            plano_id = Planos.Bronze, id = idForjado, status = "INATIVO", data_cadastro = "2000-01-01T00:00:00Z"
        }));
        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var corpo = await resposta.CorpoAsync();
        var id = corpo.GetProperty("id").GetGuid();
        Assert.NotEqual(idForjado, id);
        Assert.Equal("ATIVO", corpo.GetProperty("status").GetString());
        Assert.True(corpo.GetProperty("data_cadastro").GetDateTime() >= antes);
        Assert.Equal(HttpStatusCode.OK, (await fixture.Client.GetAsync(resposta.Headers.Location)).StatusCode);
        await fixture.UsarBancoAsync(async db => Assert.True(await db.Beneficiarios.AnyAsync(b => b.Id == id && b.Cpf == "52998224725")));
    }

    [Theory]
    [InlineData("11111111111")]
    [InlineData("52998224724")]
    [InlineData("abcdefghijk")]
    [InlineData(null)]
    public async Task Cpf_invalido_nao_grava(string? cpf)
    {
        var resposta = await fixture.Client.PostAsync("/beneficiarios", Http.Json(new {
            nome_completo = "Maria da Silva", cpf, data_nascimento = "1990-05-12", plano_id = Planos.Bronze
        }));
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        await fixture.UsarBancoAsync(async db => Assert.Equal(0, await db.Beneficiarios.CountAsync()));
    }

    [Fact]
    public async Task Cadastros_simultaneos_com_mesmo_cpf_gravam_apenas_um()
    {
        var respostas = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
            fixture.Client.PostAsync("/beneficiarios", Http.Json(new {
                nome_completo = "Maria da Silva", cpf = "52998224725", data_nascimento = "1990-05-12", plano_id = Planos.Bronze
            }))));
        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Conflict);
        await fixture.UsarBancoAsync(async db => Assert.Equal(1, await db.Beneficiarios.CountAsync()));
    }

    [Fact]
    public async Task Plano_excluido_nao_pode_receber_cadastro()
    {
        await fixture.Client.DeleteAsync($"/planos/{Planos.Bronze}");
        var resposta = await fixture.Client.PostAsync("/beneficiarios", Http.Json(new {
            nome_completo = "Maria da Silva", cpf = "52998224725", data_nascimento = "1990-05-12", plano_id = Planos.Bronze
        }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
    }
}
