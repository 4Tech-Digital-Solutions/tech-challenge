using Desafio.Api.Dominio;
using Npgsql;
using Desafio.Api.Infraestrutura;
using Microsoft.EntityFrameworkCore;

namespace Desafio.Api.Aplicacao;

public class BeneficiarioServico(AppDbContext db)
{
    public async Task<Beneficiario> CriarAsync(BeneficiarioCriarDados dados, CancellationToken cancellationToken)
    {
        ValidacaoDeBeneficiario.Validar(dados.NomeCompleto, dados.Cpf, dados.DataNascimento, dados.PlanoId);
        if (!await db.Planos.AnyAsync(p => p.Id == dados.PlanoId, cancellationToken))
            throw new NaoProcessavelException("Plano não encontrado", [new("plano_id", "inexistente ou excluído")]);
        if (await db.Beneficiarios.IgnoreQueryFilters().AnyAsync(b => b.Cpf == dados.Cpf, cancellationToken))
            throw new ConflitoException("CPF já cadastrado", [new("cpf", "duplicado")]);

        var beneficiario = new Beneficiario
        {
            Id = Guid.NewGuid(), NomeCompleto = dados.NomeCompleto!.Trim(), Cpf = dados.Cpf!,
            DataNascimento = dados.DataNascimento!.Value, PlanoId = dados.PlanoId!.Value,
            Status = StatusBeneficiario.ATIVO, DataCadastro = DateTime.UtcNow
        };
        db.Beneficiarios.Add(beneficiario);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: "23505", ConstraintName: "IX_Beneficiarios_Cpf" })
        {
            throw new ConflitoException("CPF já cadastrado", [new("cpf", "duplicado")]);
        }
        return beneficiario;
    }

    public async Task<Beneficiario> ObterAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Beneficiarios.FirstOrDefaultAsync(b => b.Id == id, cancellationToken)
        ?? throw new NaoEncontradoException("Beneficiário não encontrado");

    public async Task<Beneficiario> AtualizarAsync(Guid id, BeneficiarioAtualizarDados dados, CancellationToken cancellationToken)
    {
        var beneficiario = await ObterAsync(id, cancellationToken);
        var planoAnterior = beneficiario.PlanoId;
        beneficiario.Atualizar(dados.NomeCompleto, dados.DataNascimento, dados.PlanoId, dados.Status);
        // SPEC 4.2: quem já estava no plano antes da exclusão continua vinculado a ele.
        // Só uma troca de plano é nova referência e precisa apontar para plano existente.
        if (dados.PlanoId != planoAnterior &&
            !await db.Planos.AnyAsync(p => p.Id == dados.PlanoId, cancellationToken))
            throw new NaoProcessavelException("Plano não encontrado", [new("plano_id", "inexistente ou excluído")]);
        await db.SaveChangesAsync(cancellationToken);
        return beneficiario;
    }

    public async Task ExcluirAsync(Guid id, CancellationToken cancellationToken)
    {
        var beneficiario = await ObterAsync(id, cancellationToken);
        beneficiario.Excluir();
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<BeneficiariosPagina> ListarAsync(int pagina, int tamanho, string? status, Guid? planoId,
        CancellationToken cancellationToken)
    {
        if (pagina < 1 || tamanho is < 1 or > 100)
            throw new ValidacaoException("Paginação inválida", [new("pagina/tamanho", "Página >= 1; tamanho entre 1 e 100")]);
        // Filtro de exclusão explícito: o join abaixo usa IgnoreQueryFilters() para trazer o
        // nome de plano excluído, e no EF isso desliga os filtros de TODAS as entidades da
        // consulta, inclusive o HasQueryFilter de Beneficiário.
        var consulta = db.Beneficiarios.AsNoTracking().Where(b => b.ExcluidoEm == null);
        if (status is not null)
        {
            if (status is not ("ATIVO" or "INATIVO"))
                throw new ValidacaoException("Situação inválida", [new("status", "Informe ATIVO ou INATIVO")]);
            var situacao = Enum.Parse<StatusBeneficiario>(status);
            consulta = consulta.Where(b => b.Status == situacao);
        }
        if (planoId is not null) consulta = consulta.Where(b => b.PlanoId == planoId);
        var total = await consulta.CountAsync(cancellationToken);
        var deslocamento = ((long)pagina - 1) * tamanho;
        if (deslocamento >= total) return new([], pagina, tamanho, total);
        // Duas consultas por página: contagem e dados, sem consultas por beneficiário.
        var dados = await (
            from beneficiario in consulta.OrderBy(b => b.DataCadastro).ThenBy(b => b.Id)
                .Skip((int)deslocamento).Take(tamanho)
            join plano in db.Planos.IgnoreQueryFilters().AsNoTracking()
                on beneficiario.PlanoId equals plano.Id into planos
            from plano in planos.DefaultIfEmpty()
            orderby beneficiario.DataCadastro, beneficiario.Id
            select new Beneficiario
            {
                Id = beneficiario.Id, NomeCompleto = beneficiario.NomeCompleto, Cpf = beneficiario.Cpf,
                DataNascimento = beneficiario.DataNascimento, Status = beneficiario.Status,
                PlanoId = beneficiario.PlanoId, Plano = plano, DataCadastro = beneficiario.DataCadastro
            }).ToListAsync(cancellationToken);
        return new(dados, pagina, tamanho, total);
    }
}

public sealed record BeneficiarioCriarDados(string? NomeCompleto, string? Cpf, DateOnly? DataNascimento, Guid? PlanoId);
public sealed record BeneficiarioAtualizarDados(string? NomeCompleto, DateOnly? DataNascimento, Guid? PlanoId, StatusBeneficiario? Status);
public sealed record BeneficiariosPagina(IReadOnlyList<Beneficiario> Dados, int Pagina, int Tamanho, int Total);
