import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { API_BASE } from '../nucleo/api';

export type StatusBeneficiario = 'ATIVO' | 'INATIVO';
export interface BeneficiarioCadastro {
  nome_completo: string;
  cpf: string;
  data_nascimento: string;
  plano_id: string;
}
export interface Beneficiario extends BeneficiarioCadastro {
  id: string;
  status: StatusBeneficiario;
  data_cadastro: string;
  plano_nome?: string;
}
export interface BeneficiarioAtualizacao {
  nome_completo: string;
  data_nascimento: string;
  plano_id: string;
  status: StatusBeneficiario;
}
export interface PaginaBeneficiarios {
  dados: Beneficiario[];
  pagina: number;
  tamanho: number;
  total: number;
}
export interface FiltroBeneficiarios {
  pagina: number;
  tamanho: number;
  status: StatusBeneficiario | '';
  plano_id: string;
}
@Injectable({ providedIn: 'root' })
export class BeneficiarioServico {
  private readonly http = inject(HttpClient);
  private readonly base = inject(API_BASE);

  listar(filtro: FiltroBeneficiarios) {
    let params = new HttpParams().set('pagina', filtro.pagina).set('tamanho', filtro.tamanho);
    if (filtro.status) params = params.set('status', filtro.status);
    if (filtro.plano_id) params = params.set('plano_id', filtro.plano_id);
    return this.http.get<PaginaBeneficiarios>(`${this.base}/beneficiarios`, { params });
  }
  criar(dados: BeneficiarioCadastro) {
    return this.http.post<Beneficiario>(`${this.base}/beneficiarios`, dados);
  }
  atualizar(id: string, dados: BeneficiarioAtualizacao) {
    return this.http.put<Beneficiario>(`${this.base}/beneficiarios/${id}`, dados);
  }
  excluir(id: string) {
    return this.http.delete<void>(`${this.base}/beneficiarios/${id}`);
  }
}
