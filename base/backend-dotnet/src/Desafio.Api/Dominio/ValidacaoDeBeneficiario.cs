namespace Desafio.Api.Dominio;

public static class ValidacaoDeBeneficiario
{
    public static void Validar(string? nome, string? cpf, DateOnly? nascimento, Guid? planoId)
    {
        var erros = new List<DetalheErro>();
        if (string.IsNullOrWhiteSpace(nome) || nome.Trim().Length is < 3 or > 120)
            erros.Add(new("nome_completo", "Informe entre 3 e 120 caracteres"));
        if (!CpfValido(cpf))
            erros.Add(new("cpf", "Informe um CPF válido com 11 dígitos, sem máscara"));
        if (nascimento is null || nascimento == DateOnly.MinValue || nascimento >= DateOnly.FromDateTime(DateTime.UtcNow))
            erros.Add(new("data_nascimento", "Informe uma data no passado"));
        if (planoId is null || planoId == Guid.Empty)
            erros.Add(new("plano_id", "Informe um plano"));
        if (erros.Count > 0)
            throw new ValidacaoException("Dados do beneficiário inválidos", erros);
    }

    public static bool CpfValido(string? cpf)
    {
        if (cpf is null || cpf.Length != 11 || cpf.Any(c => c < '0' || c > '9') || cpf.Distinct().Count() == 1)
            return false;
        for (var tamanho = 9; tamanho <= 10; tamanho++)
        {
            var soma = 0;
            for (var i = 0; i < tamanho; i++) soma += (cpf[i] - '0') * (tamanho + 1 - i);
            var digito = soma * 10 % 11;
            if (digito == 10) digito = 0;
            if (cpf[tamanho] - '0' != digito) return false;
        }
        return true;
    }
}
