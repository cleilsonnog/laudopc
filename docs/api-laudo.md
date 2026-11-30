# API de envio do laudo (programa → painel)

`POST {PAINEL}/api/v1/laudos`

Cabeçalhos:
- `Authorization: Bearer LPC-XXXXX-XXXXX-XXXXX-XXXXX` (chave de licença da loja)
- `Content-Type: application/json`

Corpo: JSON do laudo, no máximo 512 KB. O formato completo, com os limites de cada campo, está em
`painel/src/lib/laudo-schema.ts`, que é a fonte da verdade. Há um exemplo em `painel/scripts/enviar-exemplo.ts`.

Resumo dos campos (versão 1):
- `version`: sempre `1`. Uma mudança incompatível cria uma nova versão.
- `agentVersion`: a versão do programa.
- `generatedAt`: data e hora ISO 8601 com fuso, por exemplo `2026-11-29T14:00:00-03:00`.
- `service`: `customerName` (obrigatório), `customerPhone`, `osNumber`, `technician`, `complaint`.
- `computer`: `name`, `kind` (`DESKTOP`, `NOTEBOOK` ou `OUTRO`), `manufacturer`, `model`, `serial`, `os`,
  `osInstalledAt`, `cpu`, `ramMb`, `gpu[]`, `disks[]`.
- `checks[]`: uma entrada por etapa da análise.
  - Campos: `id`, `title`, `status`, `summary`, `details[] {label, value}`, `recommendation`.
  - `status` é `OK`, `ATENCAO`, `CRITICO` ou `NAO_TESTADO`.
  - O painel mostra qualquer etapa nova sem precisar ser atualizado.
- `budget`: `items[]` e `note`.
  - Cada item tem `priority`, `title`, `reason`, `benefit`, `priceCents` e `removedAtStore`.
  - `priority` é `URGENTE`, `RECOMENDADO`, `PLANO` ou `OPCIONAL`.
  - `removedAtStore: true` marca o item que o cliente recusou no balcão (a lixeira). Quando o item é
    urgente, o laudo mostra "não realizado a pedido do cliente".

Respostas:

| Código | Corpo | Quando |
|---|---|---|
| 201 | `{ id, code, url, expiresAt, osNumber }` | O laudo foi salvo. `url` é o link público para o QR code e vale 30 dias. Se o laudo veio sem `osNumber`, o painel dá o próximo número da loja e devolve em `osNumber`. |
| 400 | `{ error: "invalid_json" }` | O corpo não é um JSON válido. |
| 401 | `{ error: "unauthorized" \| "invalid_license" }` | A chave está ausente, é inválida ou foi revogada, ou a loja está desativada. |
| 413 | `{ error: "too_large" }` | O corpo passou de 512 KB. |
| 422 | `{ error: "invalid_laudo", issues: [{path, message}] }` | O laudo não segue o formato. |
| 429 | `{ error: "rate_limited" }` | Mais de 120 envios por hora com a mesma chave. |

O programa deve sempre gerar o laudo em HTML localmente. O envio ao painel é um extra: se falhar por
falta de internet, o programa pode tentar de novo depois.

# Tabela de preços (painel → programa)

`GET {PAINEL}/api/v1/servicos`, com o mesmo cabeçalho `Authorization: Bearer LPC-...`.

O programa chama ao abrir. Guarda a resposta em `tabela-precos.json`, ao lado do `.exe`, e usa essa cópia
quando está sem internet.

Resposta 200:

```json
{
  "store": { "name": "...", "city": "...", "whatsapp": "11912345678", "footerNote": "..." },
  "nextOsNumber": "002",
  "services": [
    { "code": "DISCO_TROCA", "title": "Troca do disco por SSD + cópia dos arquivos", "benefit": "...", "priceCents": 45000 }
  ]
}
```

- `code` é o gatilho da sugestão automática, ou `null` quando o serviço só entra se o técnico adicionar.
  - Valores: `DISCO_TROCA`, `SSD`, `ESPACO`, `MEMORIA`, `BATERIA`, `SISTEMA`, `LIMPEZA`, `TECLADO`, `VIDEO`.
  - A lista fica em `painel/src/lib/servicos.ts` e `agente/LaudoPC/Core/Orcamento.cs`.
- `nextOsNumber` é o maior número de OS já usado pela loja + 1, mantendo os zeros à esquerda ("001" → "002").
  OS com letras não entram na conta. O programa usa esse valor para preencher o campo "Nº da OS".
- `priceCents: 0` significa que o serviço ainda está sem preço: o técnico preenche no programa.
- `store` completa os dados da loja quando o `laudopc.ini` não tem a seção `[loja]`.
- Erros: `401` (chave inválida ou revogada) e `429` (mais de 120 consultas por hora com a mesma chave).
