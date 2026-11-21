# Segurança

Revisão feita em 19/11/2026 sobre todo o projeto: API, site, banco, Docker, Caddy, deploy e histórico do Git.
Cada proteção abaixo foi testada contra a aplicação rodando no Docker, como na VPS (seção [Testes](#testes)).

**Situação:** um ponto importante continua aberto e depende de você: **sem domínio não há HTTPS**
(veja [HTTPS](#https-o-ponto-que-falta)). Todo o resto que se aplica ao sistema de hoje está feito e testado.

## Resumo por item

| Item | Situação | O que foi feito |
|---|---|---|
| Login seguro | Feito | Token assinado de 12 h; senha errada e e-mail inexistente dão a mesma resposta no mesmo tempo; usuário desativado e loja cancelada barrados; sessão conferida no banco a cada requisição |
| Senhas com hash | Feito | PBKDF2-SHA512 com sal e 100 mil iterações (padrão do ASP.NET Identity). Nem o banco nem o `.env` guardam a senha |
| Limite de requisições | Feito | Login: 10/min por IP **e** 5 erros em 15 min por e-mail; API inteira: 300/min por IP. IP falso no cabeçalho é ignorado |
| Rotas de admin trancadas | Feito | Toda rota exige login por padrão; `/admin/*` exige perfil Admin. Dono e vendedor recebem 403 |
| Chaves escondidas | Feito | Nenhuma chave no site. Segredos só no `.env` da VPS (permissão 600) e nos secrets do GitHub |
| Variáveis de ambiente | Feito | Em produção a API **não sobe** com senha do banco fraca/conhecida, `JWT_CHAVE` curta ou hash do administrador inválido/pela metade |
| Banco protegido | Feito | Sem porta aberta na VPS; no computador de desenvolvimento, só `127.0.0.1`; senha aleatória de 48 caracteres; cada loja só enxerga os próprios dados (filtro + chaves compostas) |
| Consultas parametrizadas | Feito (já era) | Todo acesso ao banco é pelo EF Core; não existe SQL montado à mão fora das migrations |
| Validação no servidor | Feito | Login confere formato e tamanho; regras de negócio validadas nas classes do domínio; corpo da requisição limitado a 1 MB |
| XSS | Feito | React escapa todo texto; nenhum HTML montado à mão; política de conteúdo (CSP) só aceita scripts do próprio site |
| Cabeçalhos de segurança | Feito | CSP, `nosniff`, anti-iframe, `Referrer-Policy`, `Permissions-Policy`, HSTS (com HTTPS), sem cabeçalho `Server` |
| CORS | Feito | Nenhum outro site é liberado (site e API no mesmo endereço) |
| Registro e monitoramento | Feito | Eventos `SEGURANCA` no log; resumo com `deploy/ver-seguranca.sh`; logs com rotação |
| Modo debug em produção | Feito | Ambiente `Production`; sem documentação da API, sem pilha de erro na resposta, sem `.pdb`, sem source maps |
| Arquivos expostos | Feito | `.env`, `.git`, `.json`, `.yml`, `.sql`, `.bak` respondem 404; imagens Docker sem `.env`; o site serve só 3 arquivos |
| Dependências vulneráveis | Corrigido | Vite 5 → 8 (falha no servidor de desenvolvimento). `npm audit` e NuGet: 0 vulnerabilidades |
| Pacotes sem uso | Conferido | Nenhum: todos os pacotes são usados |
| Histórico do Git | Conferido | gitleaks em 13 commits: nada. Achado manual: a senha `cobranca_dev` (veja abaixo) |
| Trocar chaves vazadas | Conferido | Nenhuma chave de produção vazou. `cobranca_dev` agora é recusada em produção |
| Deploy (GitHub Actions) | Reforçado | Workflow só com permissão de leitura; identidade da VPS pode ser fixada (`VPS_KNOWN_HOSTS`) |
| **HTTPS** | **Pendente (você)** | Automático assim que houver domínio. Sem domínio, o tráfego vai sem criptografia |
| Cookies de sessão | Não se aplica | O sistema não usa cookies (motivo abaixo) |
| CSRF | Não se aplica | Consequência de não usar cookies (motivo abaixo) |
| Link de trocar senha | Não existe ainda | Regras para quando for feito, abaixo |
| Upload de arquivos | Não existe ainda | Fotos ficam no navegador; regras para quando for feito, abaixo |
| Preço e pagamento no servidor | Regras prontas, rotas não | O domínio já impõe; as rotas de venda e pagamento são a próxima etapa |

## HTTPS: o ponto que falta

O Caddy emite o certificado e redireciona HTTP → HTTPS sozinho, **mas só com um domínio**. Sem HTTPS, quem estiver
na mesma rede (Wi-Fi público, por exemplo) pode ler a senha no momento do login e o token da sessão.
Antes de usar com clientes, escolha uma das opções:

1. **Domínio próprio (recomendado):** registre um (um `.com.br` custa em torno de R$ 40/ano no registro.br), crie um
   registro **A** apontando para o IP da VPS e preencha `DOMINIO=app.seudominio.com.br` no `~/appderifeiro/.env`.
2. **Sem comprar nada, para testar:** use o serviço gratuito sslip.io, que transforma o IP em nome. Para o IP
   `203.0.113.10`, preencha `DOMINIO=203-0-113-10.sslip.io`. Costuma funcionar; se o certificado não sair
   (limite do Let's Encrypt para esse serviço compartilhado), use a opção 1.

Depois de mudar o `.env`, rode o deploy de novo (aba Actions → Deploy VPS → Run workflow). O HSTS passa a valer
sozinho quando o site estiver em HTTPS.

## Por que cookies e CSRF não se aplicam

O login devolve um token que o site guarda no `sessionStorage` (apagado ao fechar a aba) e manda no cabeçalho
`Authorization` de cada chamada. O navegador **nunca** manda esse token sozinho. É justamente por isso que um ataque
CSRF (um site malicioso fazendo o navegador da vítima disparar uma ação) não tem como funcionar aqui.

O ponto fraco desse modelo é o XSS: um script malicioso na página poderia ler o token. Essa porta está fechada pela
CSP, que só aceita scripts do próprio site, e pelo React, que escapa todo texto.

Trocar por cookie `HttpOnly` não compensa agora: cookie `Secure` exige HTTPS, que ainda não existe, e o futuro app
offline do vendedor também vai precisar de token. Se um dia mudar para cookie: `HttpOnly`, `Secure`,
`SameSite=Strict` e proteção CSRF.

## Achado no histórico do Git

O commit `0efe6fe` ("Move segredos do banco para o arquivo .env") tirou do código a senha `cobranca_dev`, que era a
do banco local de desenvolvimento. Ela continua no histórico. Por que isso não é um problema:

- o repositório é privado;
- a senha do banco da VPS é gerada aleatoriamente pelo deploy e nunca passou pelo Git;
- a API agora se recusa a subir em produção com `cobranca_dev`, com `troque_esta_senha` ou com outras senhas conhecidas.

Não precisa reescrever o histórico. Se você usa `cobranca_dev` no seu computador, pode trocar no seu `.env`, mas é opcional.

A senha `123456` das contas de demonstração das lojas é pública de propósito. Essas contas existem só no navegador,
com dados de exemplo, e não passam pela API nem dão acesso a dados reais. O administrador é a única conta que
entra pela API, e a dele fica no `.env` da VPS, só como hash, criada com `deploy/criar-admin.sh`.

## Monitoramento

Todo evento de segurança vai para o log da API com o prefixo `SEGURANCA`. Nunca entram senha, chave nem token.

| Evento | Quando |
|---|---|
| `login_ok` | Login com sucesso |
| `login_falhou` | Senha errada ou e-mail inexistente (com a contagem de erros do e-mail) |
| `login_bloqueado` | E-mail travado depois de 5 senhas erradas em 15 minutos |
| `login_recusado` | Senha certa, mas conta desativada ou loja cancelada |
| `token_invalido` | Token adulterado, vencido ou assinado com outra chave |
| `sessao_revogada` | Token válido de alguém que foi desativado, teve o perfil trocado ou a loja cancelada |
| `acesso_negado` | Pessoa logada tentando uma rota de outro perfil (ex.: vendedor em `/admin`) |
| `limite_excedido` | Passou do limite de requisições |
| `configuracao` | Problema de configuração ao subir a API |

Na VPS:

```bash
bash ~/appderifeiro/codigo/deploy/ver-seguranca.sh        # últimas 24 horas
bash ~/appderifeiro/codigo/deploy/ver-seguranca.sh 2h     # últimas 2 horas
```

O resumo mostra os eventos por tipo, os IPs com mais eventos suspeitos e os e-mails com mais senhas erradas.
Não existe alerta automático (e-mail ou WhatsApp quando algo acontece); vale olhar o resumo de vez em quando.

## Para quando estas partes forem feitas

- **Rotas de venda e pagamento:** o preço vem sempre do produto no banco (RN-17), nunca do que o navegador mandar.
  O pagamento é recusado acima do saldo da parcela (RN-26) e com mais de 2 casas decimais (RN-21). Total, saldo e
  situação são calculados, nunca recebidos. As classes do domínio já fazem isso; as rotas não podem contornar.
- **Upload de fotos:** limite de tamanho por rota, conferir o tipo pelo conteúdo do arquivo (não pela extensão),
  regravar a imagem (descarta scripts e metadados como GPS), nome aleatório e guardar fora da pasta do site.
- **Trocar senha / esqueci a senha:** token aleatório de uso único, guardado só como hash, válido por 30 minutos.
  Ao trocar a senha, as sessões abertas caem. A resposta é a mesma exista ou não o e-mail.

## Riscos que continuam (conhecidos)

- **Sair não derruba o token no servidor:** "Sair" apaga o token do navegador, mas uma cópia roubada vale até
  12 horas. Desativar a pessoa derruba na hora.
- **Bloqueio por e-mail pode ser usado contra alguém:** errar a senha de propósito 5 vezes trava o e-mail de outra
  pessoa por 15 minutos. É a troca normal por proteger contra adivinhação de senha.
- **Contagens na memória:** reiniciar a API zera os bloqueios e limites.
- **Banco sem backup automático:** o comando de backup está em `docs/deploy-vps.md`, mas ninguém roda sozinho.
- **Usuário do banco com todos os poderes:** a API usa o dono do banco porque aplica as migrations ao subir.

## Testes

Rodados contra a stack completa no Docker (Caddy + API + PostgreSQL), em modo produção:

- **51 testes automatizados, todos passando.** Cobrem:
  - cabeçalhos de segurança no site e na API;
  - arquivos expostos (`/.env`, `/.git/config`...);
  - login: senha errada, e-mail inexistente, sem `@`, senha de 10 mil caracteres, injeção de SQL, desativado, cancelado, JSON quebrado sem vazar detalhes;
  - bloqueio por e-mail;
  - limites por IP no login e na API inteira;
  - rotas de admin com cada perfil;
  - token adulterado e token assinado com outra chave;
  - sessão derrubada na hora ao desativar o vendedor;
  - corpo de 1,5 MB e de 3 MB;
  - CORS;
  - os 9 eventos aparecendo no log, sem nenhuma senha, chave ou token.
- **Navegador (Playwright):** login, erros na tela, sessão ao recarregar, token adulterado, painel do dono e app do
  vendedor, com **zero violações da CSP**. O mapa da rota carrega com a CSP ligada.
- **Conferência de ambiente:** com `cobranca_dev`, uma `JWT_CHAVE` curta e um hash de administrador inválido, a API
  se recusou a subir e listou os três problemas.
- **IP falso** no cabeçalho `X-Forwarded-For`: ignorado; o limite continuou valendo.
- **Imagens Docker:** sem `.env`, chaves ou `.pdb`; a API roda com usuário sem privilégios.
- **Testes do domínio:** 49 passando.
