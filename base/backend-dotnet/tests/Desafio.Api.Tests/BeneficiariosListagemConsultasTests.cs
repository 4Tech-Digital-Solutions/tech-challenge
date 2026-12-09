using System.Net;
using Desafio.Api.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Desafio.Api.Tests;

[Collection(ColecaoDaApi.Nome)]
public class BeneficiariosListagemConsultasTests(ApiFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.LimparAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    public async Task Listar_deve_fazer_duas_consultas_independente_da_quantidade_de_planos(int quantidade)
    {
        var planos = new[] { Planos.Bronze, Planos.Prata, Planos.Ouro,
            Guid.Parse("44444444-4444-4444-4444-444444444444"),
            Guid.Parse("55555555-5555-5555-5555-555555555555") };
        for (var i = 0; i < quantidade; i++)
            await fixture.SemearBeneficiariosAsync(1, planos[i], primeiraSemente: i + 1);

        fixture.Contador.Reiniciar();
        var resposta = await fixture.Client.GetAsync("/beneficiarios");
        var corpo = await resposta.CorpoAsync();

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(2, fixture.Contador.Total);
        Assert.Equal(quantidade, corpo.GetProperty("dados").GetArrayLength());
        Assert.All(corpo.GetProperty("dados").EnumerateArray(), b => Assert.True(b.TryGetProperty("plano_id", out _)));
    }

    [Fact]
    public async Task Listar_deve_preservar_beneficiario_com_plano_excluido()
    {
        var beneficiario = (await fixture.SemearBeneficiariosAsync(1)).Single();
        await fixture.UsarBancoAsync(async db =>
        {
            var plano = await db.Planos.SingleAsync(p => p.Id == Planos.Bronze);
            plano.Excluir();
            await db.SaveChangesAsync();
        });

        fixture.Contador.Reiniciar();
        var resposta = await fixture.Client.GetAsync("/beneficiarios");
        var corpo = await resposta.CorpoAsync();

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal(2, fixture.Contador.Total);
        Assert.Equal(beneficiario.Id, Assert.Single(corpo.GetProperty("dados").EnumerateArray()).GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Listar_nao_devolve_beneficiario_excluido_nos_dados()
    {
        // Regressão: o IgnoreQueryFilters() do join com Planos desligava também o filtro de
        // exclusão de Beneficiário. O total vinha certo (CountAsync não tem o join), mas o
        // excluído aparecia em "dados".
        var semeados = await fixture.SemearBeneficiariosAsync(3);
        var excluido = semeados[1];
        await fixture.Client.DeleteAsync($"/beneficiarios/{excluido.Id}");

        var corpo = await (await fixture.Client.GetAsync("/beneficiarios")).CorpoAsync();
        var ids = corpo.GetProperty("dados").EnumerateArray().Select(b => b.GetProperty("id").GetGuid()).ToList();

        Assert.Equal(2, corpo.GetProperty("total").GetInt32());
        Assert.Equal(2, ids.Count);
        Assert.DoesNotContain(excluido.Id, ids);
    }
}
