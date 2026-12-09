namespace Desafio.Api.Dominio;

public enum StatusBeneficiario
{
    ATIVO,
    INATIVO
}

public class Beneficiario
{
    public DateTime? ExcluidoEm { get; private set; }

    public void Excluir() => ExcluidoEm = DateTime.UtcNow;

    public void Atualizar(string? nome, DateOnly? nascimento, Guid? planoId, StatusBeneficiario? status)
    {
        if (status is null || !Enum.IsDefined(status.Value))
            throw new ValidacaoException("Situação inválida", [new("status", "Informe ATIVO ou INATIVO")]);
        if (Status == StatusBeneficiario.INATIVO &&
            (NomeCompleto != nome?.Trim() || DataNascimento != nascimento || PlanoId != planoId))
            throw new ConflitoException("Beneficiário inativo não permite alteração dos dados cadastrais");
        ValidacaoDeBeneficiario.Validar(nome, Cpf, nascimento, planoId);
        NomeCompleto = nome!.Trim();
        DataNascimento = nascimento!.Value;
        PlanoId = planoId!.Value;
        Status = status.Value;
    }

    public Guid Id { get; set; }

    public string NomeCompleto { get; set; } = null!;

    public string Cpf { get; set; } = null!;

    public DateOnly DataNascimento { get; set; }

    public StatusBeneficiario Status { get; set; }

    public Guid PlanoId { get; set; }

    public Plano? Plano { get; set; }

    public DateTime DataCadastro { get; set; }
}
