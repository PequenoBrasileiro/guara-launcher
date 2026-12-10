<div align="center">

<img src="assets/github-banner.svg" width="100%" alt="GUARÁ Launcher"/>

<br/>

![Windows](https://img.shields.io/badge/Windows-x64-202B24?style=for-the-badge&logo=windows)
![DotNet](https://img.shields.io/badge/.NET-8.0-512BD4?style=for-the-badge&logo=dotnet)
![CSharp](https://img.shields.io/badge/C%23-Launcher-477B52?style=for-the-badge)
![Brazil](https://img.shields.io/badge/Brasil-PT--BR-DF8844?style=for-the-badge)
![Status](https://img.shields.io/badge/Status-Experimental-E6AA45?style=for-the-badge)

**Um launcher brasileiro com foco em desempenho,
compatibilidade e simplicidade.**

[Sobre](#sobre) •
[Funcionalidades](#funcionalidades) •
[Compilação](#compilação) •
[Créditos](#créditos)

</div>

<!-- GUARA-DOWNLOAD-START -->
<div align="center">

[![Download](https://img.shields.io/badge/DOWNLOAD-GUARA_0.3.0-477B52?style=for-the-badge&logo=windows&logoColor=white)](https://github.com/PequenoBrasileiro/guara-launcher/releases/download/v0.3.0/Guara.zip)

**Windows x64 | ZIP | Versao experimental**

[Notas da versao](https://github.com/PequenoBrasileiro/guara-launcher/releases/tag/v0.3.0) | [Todas as versoes](https://github.com/PequenoBrasileiro/guara-launcher/releases)

</div>

<!-- GUARA-DOWNLOAD-END -->

---

## Sobre

O **GUARÁ** é um launcher independente para Windows,
desenvolvido com o objetivo de simplificar a configuração,
execução e monitoramento de runtimes de compatibilidade.

O projeto possui identidade visual brasileira, interface
em português e opções destinadas tanto a iniciantes
quanto a usuários experientes.

## Funcionalidades

| Recurso | Descrição |
|:--|:--|
| Configuração inicial | Seleção e validação da pasta do jogo |
| Interface independente | Sem dependência do launcher Old Wolf |
| Perfis gráficos | Configurações de qualidade e desempenho |
| Modo avançado | Personalização técnica do runtime |
| Diagnóstico | Monitoramento e análise de logs |
| Shaders | Ferramentas de preparação e compilação |
| Configurações | Gerenciamento local de preferências |
| Backups | Preservação das configurações |

## Arquitetura

O projeto utiliza C# e .NET 8 para a interface desktop,
com integração ao runtime VIctory desenvolvido em Rust.

    GUARÁ Launcher
          |
          +-- Interface desktop
          +-- Configurações
          +-- Diagnóstico
          +-- Gerenciamento do runtime
                    |
                    +-- VIctory

## Requisitos

- Windows x64.
- .NET 8 Desktop Runtime.
- Hardware e drivers compatíveis com o runtime utilizado.
- Arquivos de jogos obtidos legalmente.
- SDK .NET 8 para compilação do código-fonte.

Os requisitos específicos de hardware dependem da
versão do runtime.

## Compilação

Abra o terminal na raiz do repositório:

    dotnet publish src/Guara/Guara.csproj -c Release -r win-x64 --self-contained false -o dist/Guara

O executável será gerado na pasta `dist/Guara`.

O runtime e suas dependências precisam ser fornecidos
separadamente, respeitando as respectivas licenças.

## Roadmap

- [x] Launcher independente.
- [x] Seleção da pasta do jogo.
- [x] Configurações básicas e avançadas.
- [x] Integração com o runtime.
- [ ] Aprimoramento contínuo da interface.
- [ ] Validação de compatibilidade gráfica.
- [ ] Melhorias de estabilidade.
- [ ] Documentação completa.
- [ ] Distribuição de versões revisadas.

## Estado do projeto

O GUARÁ está em desenvolvimento experimental.

Problemas gráficos, travamentos e incompatibilidades
podem ocorrer. Não há garantia de desempenho ou
estabilidade em qualquer configuração de hardware.

## Créditos

O GUARÁ reconhece o trabalho dos desenvolvedores
e colaboradores dos projetos VIctory e Old Wolf,
assim como dos componentes de terceiros utilizados.

O launcher possui implementação própria. O runtime
integrado deriva de trabalhos comunitários existentes.

## Licenciamento

Consulte os arquivos de licença e avisos de terceiros
quando disponíveis. Não presuma que todos os componentes
possuem a mesma licença.

Este repositório não distribui jogos ou arquivos
proprietários de jogos sem autorização.

---

<div align="center">

**GUARÁ PROJECT**

Desenvolvido no Brasil.

</div>