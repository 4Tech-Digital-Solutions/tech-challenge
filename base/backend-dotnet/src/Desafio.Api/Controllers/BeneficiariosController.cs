using Desafio.Api.Api.Contratos;
using Desafio.Api.Aplicacao;
using Microsoft.AspNetCore.Mvc;

namespace Desafio.Api.Controllers;

[ApiController]
[Route("beneficiarios")]
[Produces("application/json")]
public class BeneficiariosController : ControllerBase
{
    private readonly BeneficiarioServico _servico;

    public BeneficiariosController(BeneficiarioServico servico) => _servico = servico;

    [HttpPost]
    [ProducesResponseType(typeof(BeneficiarioResponse), StatusCodes.Status201Created)]
    [ProducesResponseType<ErroResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErroResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErroResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Criar([FromBody] BeneficiarioCriarRequest dados, CancellationToken cancellationToken)
    {
        var beneficiario = await _servico.CriarAsync(new BeneficiarioCriarDados(dados.NomeCompleto, dados.Cpf, dados.DataNascimento, dados.PlanoId), cancellationToken);
        return CreatedAtAction(nameof(Obter), new { id = beneficiario.Id }, BeneficiarioResponse.De(beneficiario));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType<BeneficiarioResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErroResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Obter(Guid id, CancellationToken cancellationToken) =>
        Ok(BeneficiarioResponse.De(await _servico.ObterAsync(id, cancellationToken)));

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(BeneficiarioResponse), StatusCodes.Status200OK)]
    [ProducesResponseType<ErroResponse>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ErroResponse>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ErroResponse>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ErroResponse>(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> Atualizar(Guid id, [FromBody] BeneficiarioAtualizarRequest dados, CancellationToken cancellationToken)
    {
        var beneficiario = await _servico.AtualizarAsync(id,
            new BeneficiarioAtualizarDados(dados.NomeCompleto, dados.DataNascimento, dados.PlanoId, dados.Status), cancellationToken);
        return Ok(BeneficiarioResponse.De(beneficiario));
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ErroResponse>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken cancellationToken)
    {
        await _servico.ExcluirAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpGet]
    [ProducesResponseType<BeneficiariosPaginaResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ErroResponse>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Listar(CancellationToken cancellationToken,
        [FromQuery] int pagina = 1, [FromQuery] int tamanho = 10,
        [FromQuery] string? status = null, [FromQuery(Name = "plano_id")] Guid? planoId = null)
    {
        var resultado = await _servico.ListarAsync(pagina, tamanho, status, planoId, cancellationToken);
        return Ok(new BeneficiariosPaginaResponse(resultado.Dados.Select(BeneficiarioResponse.De).ToList(), resultado.Pagina, resultado.Tamanho, resultado.Total));
    }
}
