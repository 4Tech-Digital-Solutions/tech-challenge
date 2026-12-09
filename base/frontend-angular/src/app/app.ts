import { Component } from '@angular/core';

import { BeneficiarioCadastroComponente } from './beneficiarios/beneficiario-cadastro';

import { PlanosLista } from './planos/planos-lista';

@Component({
  selector: 'app-root',
  imports: [PlanosLista, BeneficiarioCadastroComponente],
  templateUrl: './app.html',
  styleUrl: './app.css'
})
export class App {}
