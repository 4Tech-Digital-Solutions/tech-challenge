using Desafio.Api.Dominio;

namespace Desafio.Api.Api.Contratos;

public sealed record BeneficiarioCriarRequest(string? NomeCompleto, string? Cpf, DateOnly? DataNascimento, Guid? PlanoId);

public sealed record BeneficiarioAtualizarRequest(string? NomeCompleto, DateOnly? DataNascimento, Guid? PlanoId, StatusBeneficiario? Status);

public sealed record BeneficiarioResponse(Guid Id, string NomeCompleto, string Cpf,
    DateOnly DataNascimento, StatusBeneficiario Status, Guid PlanoId, DateTime DataCadastro, string? PlanoNome = null)
{
    public static BeneficiarioResponse De(Beneficiario b) =>
        new(b.Id, b.NomeCompleto, b.Cpf, b.DataNascimento, b.Status, b.PlanoId, b.DataCadastro, b.Plano?.Nome);
}

public sealed record BeneficiariosPaginaResponse(IReadOnlyList<BeneficiarioResponse> Dados, int Pagina, int Tamanho, int Total);
