import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule, NgForm } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import { Subscription } from 'rxjs';
import { PlanoServico } from '../planos/plano-servico';
import { Plano } from '../planos/plano';
import { mensagemDeErro } from '../nucleo/api';
import {
  Beneficiario, BeneficiarioCadastro, BeneficiarioServico,
  FiltroBeneficiarios, StatusBeneficiario
} from './beneficiario-servico';

@Component({
  selector: 'app-beneficiario-cadastro',
  imports: [FormsModule],
  templateUrl: './beneficiario-cadastro.html',
  styleUrl: './beneficiario-cadastro.css'
})
export class BeneficiarioCadastroComponente {
  private readonly servico = inject(BeneficiarioServico);
  private readonly planoServico = inject(PlanoServico);
  private readonly destroyRef = inject(DestroyRef);
  private consulta?: Subscription;
  readonly planos = signal<Plano[]>([]);
  readonly itens = signal<Beneficiario[]>([]);
  readonly total = signal(0);
  readonly carregandoPlanos = signal(true);
  readonly carregando = signal(false);
  readonly salvando = signal(false);
  readonly excluindo = signal<string | null>(null);
  readonly confirmarExclusao = signal<Beneficiario | null>(null);
  readonly editando = signal<Beneficiario | null>(null);
  readonly erroPlanos = signal('');
  readonly erro = signal('');
  readonly erroLista = signal('');
  readonly sucesso = signal('');
  readonly hoje = this.dataLocal();
  filtro: FiltroBeneficiarios = { pagina: 1, tamanho: 10, status: '', plano_id: '' };
  dados: BeneficiarioCadastro = this.novo();
  status: StatusBeneficiario = 'ATIVO';

  constructor() { this.carregarPlanos(); this.carregarLista(); }

  carregarPlanos() {
    this.carregandoPlanos.set(true);
    this.erroPlanos.set('');
    this.planoServico.listar().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: planos => { this.planos.set(planos); this.carregandoPlanos.set(false); },
      error: (erro: HttpErrorResponse) => {
        this.erroPlanos.set(mensagemDeErro(erro)); this.carregandoPlanos.set(false);
      }
    });
  }

  carregarLista() {
    // Cancela respostas antigas quando a pessoa muda filtros ou página rapidamente.
    this.consulta?.unsubscribe();
    this.carregando.set(true);
    this.erroLista.set('');
    this.consulta = this.servico.listar({ ...this.filtro }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: pagina => {
        if (pagina.dados.length === 0 && pagina.total > 0 && this.filtro.pagina > 1) {
          this.filtro.pagina = Math.ceil(pagina.total / this.filtro.tamanho);
          this.carregarLista();
          return;
        }
        this.itens.set(pagina.dados); this.total.set(pagina.total); this.carregando.set(false);
      },
      error: (erro: HttpErrorResponse) => {
        this.erroLista.set(mensagemDeErro(erro)); this.carregando.set(false);
      }
    });
  }

  filtrar() { this.filtro.pagina = 1; this.carregarLista(); }
  mudarPagina(passo: number) { this.filtro.pagina += passo; this.carregarLista(); }
  get paginas() { return Math.max(1, Math.ceil(this.total() / this.filtro.tamanho)); }
  get planoIndisponivel() { return !!this.editando() && !this.planos().some(p => p.id === this.dados.plano_id); }
  get congelado() { return this.editando()?.status === 'INATIVO'; }
  nomePlano(b: Beneficiario) {
    return this.planos().find(p => p.id === b.plano_id)?.nome ?? b.plano_nome ?? 'Plano indisponível';
  }
  dataFormatada(data: string) { return data.split('-').reverse().join('/'); }

  editar(b: Beneficiario, form: NgForm) {
    this.editando.set(b); this.erro.set(''); this.sucesso.set('');
    this.dados = { nome_completo: b.nome_completo, cpf: b.cpf, data_nascimento: b.data_nascimento, plano_id: b.plano_id };
    this.status = b.status;
    form.resetForm({ nome: b.nome_completo, cpf: b.cpf, nascimento: b.data_nascimento, plano: b.plano_id, status: b.status });
  }
  cancelar(form: NgForm) {
    this.editando.set(null); this.dados = this.novo(); this.status = 'ATIVO'; this.erro.set('');
    form.resetForm({ nome: '', cpf: '', nascimento: '', plano: '', status: 'ATIVO' });
  }
  salvar(form: NgForm) {
    if (this.salvando()) return;
    this.erro.set(''); this.sucesso.set('');
    if (form.invalid || this.dados.nome_completo.trim().length < 3 ||
        !this.dados.data_nascimento || this.dados.data_nascimento >= this.hoje) {
      form.control.markAllAsTouched();
      this.erro.set('Preencha os campos, informe um CPF com 11 dígitos e uma data de nascimento no passado.');
      return;
    }
    this.salvando.set(true);
    const atual = this.editando();
    const pedido = atual
      ? this.servico.atualizar(atual.id, {
          nome_completo: this.dados.nome_completo, data_nascimento: this.dados.data_nascimento,
          plano_id: this.dados.plano_id, status: this.status
        })
      : this.servico.criar(this.dados);
    pedido.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: beneficiario => {
        this.cancelar(form);
        this.sucesso.set(`${beneficiario.nome_completo}: ${atual ? 'alterações salvas' : 'cadastro realizado'}.`);
        this.salvando.set(false); this.carregarLista();
      },
      error: (erro: HttpErrorResponse) => { this.erro.set(mensagemDeErro(erro)); this.salvando.set(false); }
    });
  }
  excluir(form: NgForm) {
    const b = this.confirmarExclusao();
    if (!b || this.excluindo()) return;
    this.excluindo.set(b.id); this.erroLista.set(''); this.sucesso.set('');
    this.servico.excluir(b.id).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        // Só altera a tela depois da confirmação de sucesso do servidor.
        if (this.editando()?.id === b.id) this.cancelar(form);
        this.confirmarExclusao.set(null); this.excluindo.set(null);
        this.sucesso.set(`${b.nome_completo} excluído.`); this.carregarLista();
      },
      error: (erro: HttpErrorResponse) => {
        this.erroLista.set(mensagemDeErro(erro)); this.excluindo.set(null); this.confirmarExclusao.set(null);
      }
    });
  }
  private novo(): BeneficiarioCadastro { return { nome_completo: '', cpf: '', data_nascimento: '', plano_id: '' }; }
  private dataLocal() {
    const data = new Date();
    return `${data.getFullYear()}-${String(data.getMonth() + 1).padStart(2, '0')}-${String(data.getDate()).padStart(2, '0')}`;
  }
}
