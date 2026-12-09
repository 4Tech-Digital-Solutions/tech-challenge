import { TestBed, ComponentFixture } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { BeneficiarioCadastroComponente } from './beneficiario-cadastro';
import { API_BASE } from '../nucleo/api';
import { Beneficiario } from './beneficiario-servico';

const BASE = 'http://teste';
const plano = { id: '11111111-1111-1111-1111-111111111111', nome: 'Bronze', codigo_registro_ans: '100001' };
const b: Beneficiario = { id: 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa', nome_completo: 'Maria da Silva', cpf: '52998224725',
  data_nascimento: '1990-05-12', plano_id: plano.id, status: 'ATIVO', data_cadastro: '2026-01-01T00:00:00Z' };

describe('Beneficiários', () => {
  let fixture: ComponentFixture<BeneficiarioCadastroComponente>;
  let http: HttpTestingController;
  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [BeneficiarioCadastroComponente],
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: API_BASE, useValue: BASE }]
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(BeneficiarioCadastroComponente);
    fixture.detectChanges();
    http.expectOne(`${BASE}/planos`).flush([plano]);
    http.expectOne(r => r.url === `${BASE}/beneficiarios`).flush({ dados: [b], pagina: 1, tamanho: 10, total: 1 });
    fixture.detectChanges(); await fixture.whenStable();
  });
  afterEach(() => http.verify());
  function clicar(texto: string) {
    const botao = Array.from(fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>)
      .find(elemento => elemento.textContent?.trim() === texto);
    expect(botao).toBeDefined(); botao!.click(); fixture.detectChanges();
  }
  it('mostra o nome do plano', () => {
    expect(fixture.nativeElement.querySelector('tbody').textContent).toContain('Bronze');
  });
  it('preserva o item quando a exclusão falha e mostra a mensagem', () => {
    clicar('Excluir'); clicar('Confirmar exclusão');
    expect(fixture.componentInstance.itens().length).toBe(1);
    http.expectOne(`${BASE}/beneficiarios/${b.id}`).flush({ mensagem: 'Não foi possível excluir', detalhes: [] },
      { status: 500, statusText: 'Erro' });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Não foi possível excluir');
    expect(fixture.componentInstance.itens().length).toBe(1);
  });
  it('recarrega a listagem após excluir com sucesso', () => {
    clicar('Excluir'); clicar('Confirmar exclusão');
    http.expectOne(`${BASE}/beneficiarios/${b.id}`).flush(null);
    http.expectOne(r => r.url === `${BASE}/beneficiarios`).flush({ dados: [], pagina: 1, tamanho: 10, total: 0 });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Nenhum beneficiário encontrado');
  });
  it('combina filtros e permite voltar à lista completa', () => {
    fixture.componentInstance.filtro.status = 'ATIVO'; fixture.componentInstance.filtro.plano_id = plano.id;
    clicar('Aplicar filtros');
    const pedido = http.expectOne(r => r.url === `${BASE}/beneficiarios`);
    expect(pedido.request.params.get('status')).toBe('ATIVO');
    expect(pedido.request.params.get('plano_id')).toBe(plano.id);
    pedido.flush({ dados: [], pagina: 1, tamanho: 10, total: 0 });
    fixture.componentInstance.filtro.status = ''; fixture.componentInstance.filtro.plano_id = '';
    clicar('Aplicar filtros');
    http.expectOne(r => r.url === `${BASE}/beneficiarios`).flush({ dados: [b], pagina: 1, tamanho: 10, total: 1 });
    expect(fixture.componentInstance.itens().length).toBe(1);
  });
  it('envia edição sem CPF e preserva o formulário em caso de conflito', async () => {
    clicar('Editar'); await fixture.whenStable(); fixture.detectChanges(); clicar('Salvar alterações');
    const pedido = http.expectOne(`${BASE}/beneficiarios/${b.id}`);
    expect(pedido.request.method).toBe('PUT'); expect(pedido.request.body.cpf).toBeUndefined();
    pedido.flush({ mensagem: 'Registro congelado', detalhes: [] }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('Registro congelado');
    expect(fixture.componentInstance.editando()?.id).toBe(b.id);
  });
  it('não envia cadastro vazio', () => { clicar('Cadastrar'); http.expectNone(r => r.method === 'POST'); });
});
