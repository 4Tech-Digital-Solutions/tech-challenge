using System.Net;
using Microsoft.EntityFrameworkCore;

namespace Desafio.Api.Tests;

[Collection(ColecaoDaApi.Nome)]
public class BeneficiariosRegressoesTests(ApiFixture fixture) : IAsyncLifetime
{
    public Task InitializeAsync() => fixture.LimparAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Theory]
    [InlineData("pagina=0")]
    [InlineData("tamanho=0")]
    [InlineData("tamanho=101")]
    [InlineData("status=OUTRO")]
    public async Task Filtros_invalidos_retornam_400(string query)
    {
        Assert.Equal(HttpStatusCode.BadRequest,
            (await fixture.Client.GetAsync($"/beneficiarios?{query}")).StatusCode);
    }

    [Fact]
    public async Task Paginas_nao_repetem_registros_e_pagina_distante_preserva_total()
    {
        await fixture.SemearBeneficiariosAsync(5);
        var ids = new List<Guid>();
        for (var pagina = 1; pagina <= 3; pagina++)
        {
            var corpo = await (await fixture.Client.GetAsync($"/beneficiarios?pagina={pagina}&tamanho=2")).CorpoAsync();
            Assert.Equal(5, corpo.GetProperty("total").GetInt32());
            ids.AddRange(corpo.GetProperty("dados").EnumerateArray().Select(b => b.GetProperty("id").GetGuid()));
        }
        Assert.Equal(5, ids.Count);
        Assert.Equal(5, ids.Distinct().Count());
        var distante = await (await fixture.Client.GetAsync("/beneficiarios?pagina=2147483647&tamanho=100")).CorpoAsync();
        Assert.Equal(0, distante.GetProperty("dados").GetArrayLength());
        Assert.Equal(5, distante.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Inativo_pode_ser_reativado_sem_alterar_cpf()
    {
        var b = (await fixture.SemearBeneficiariosAsync(1, status: "INATIVO")).Single();
        var resposta = await fixture.Client.PutAsync($"/beneficiarios/{b.Id}", Http.Json(new {
            nome_completo = b.NomeCompleto, data_nascimento = b.DataNascimento,
            plano_id = b.PlanoId, status = "ATIVO", cpf = "52998224725"
        }));
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        var corpo = await resposta.CorpoAsync();
        Assert.Equal("ATIVO", corpo.GetProperty("status").GetString());
        Assert.Equal(b.Cpf, corpo.GetProperty("cpf").GetString());
    }

    [Fact]
    public async Task Exclusao_preserva_registro_e_impede_atualizacao()
    {
        var b = (await fixture.SemearBeneficiariosAsync(1)).Single();
        Assert.Equal(HttpStatusCode.NoContent, (await fixture.Client.DeleteAsync($"/beneficiarios/{b.Id}")).StatusCode);
        await fixture.UsarBancoAsync(async db => {
            var salvo = await db.Beneficiarios.IgnoreQueryFilters().SingleAsync(x => x.Id == b.Id);
            Assert.NotNull(salvo.ExcluidoEm);
        });
        var resposta = await fixture.Client.PutAsync($"/beneficiarios/{b.Id}", Http.Json(new {
            nome_completo = b.NomeCompleto, data_nascimento = b.DataNascimento, plano_id = b.PlanoId, status = "ATIVO"
        }));
        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }
    [Theory]
    [InlineData("{}")]
    [InlineData("{\"nome_completo\":\"Ab\"}")]
    [InlineData("{\"nome_completo\":\"Maria da Silva\",\"cpf\":\"52998224725\",\"data_nascimento\":\"2999-01-01\",\"plano_id\":\"11111111-1111-1111-1111-111111111111\"}")]
    [InlineData("{\"nome_completo\":\"Maria da Silva\",\"cpf\":\"52998224725\",\"data_nascimento\":\"data inválida\",\"plano_id\":\"11111111-1111-1111-1111-111111111111\"}")]
    public async Task Cadastro_invalido_retorna_erro_estruturado(string json)
    {
        var resposta = await fixture.Client.PostAsync("/beneficiarios",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        var corpo = await resposta.CorpoAsync();
        Assert.True(corpo.TryGetProperty("mensagem", out _));
        Assert.True(corpo.GetProperty("detalhes").GetArrayLength() > 0);
    }

    [Fact]
    public async Task Status_numerico_nao_e_aceito()
    {
        var b = (await fixture.SemearBeneficiariosAsync(1)).Single();
        var resposta = await fixture.Client.PutAsync($"/beneficiarios/{b.Id}", Http.Json(new {
            nome_completo = b.NomeCompleto, data_nascimento = b.DataNascimento, plano_id = b.PlanoId, status = 0
        }));
        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Plano_excluido_preserva_nome_na_listagem_mas_rejeita_novo_vinculo()
    {
        var b = (await fixture.SemearBeneficiariosAsync(1)).Single();
        await fixture.Client.DeleteAsync($"/planos/{Planos.Bronze}");
        var pagina = await (await fixture.Client.GetAsync("/beneficiarios")).CorpoAsync();
        Assert.Equal("Bronze", Assert.Single(pagina.GetProperty("dados").EnumerateArray()).GetProperty("plano_nome").GetString());

        // Quem já estava no plano excluído continua editável sem trocar de plano (SPEC 4.2).
        var mantendo = await fixture.Client.PutAsync($"/beneficiarios/{b.Id}", Http.Json(new {
            nome_completo = "Nome Atualizado", data_nascimento = b.DataNascimento, plano_id = b.PlanoId, status = "INATIVO"
        }));
        Assert.Equal(HttpStatusCode.OK, mantendo.StatusCode);
        Assert.Equal(Planos.Bronze, (await mantendo.CorpoAsync()).GetProperty("plano_id").GetGuid());
    }

    [Fact]
    public async Task Trocar_para_plano_excluido_retorna_422()
    {
        var b = (await fixture.SemearBeneficiariosAsync(1, Planos.Prata)).Single();
        await fixture.Client.DeleteAsync($"/planos/{Planos.Bronze}");
        var resposta = await fixture.Client.PutAsync($"/beneficiarios/{b.Id}", Http.Json(new {
            nome_completo = b.NomeCompleto, data_nascimento = b.DataNascimento, plano_id = Planos.Bronze, status = "ATIVO"
        }));
        Assert.Equal(HttpStatusCode.UnprocessableEntity, resposta.StatusCode);
    }
}
