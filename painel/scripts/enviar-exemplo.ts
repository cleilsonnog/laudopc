// Envia um laudo de exemplo para o painel, como o programa fará.
// Uso: LAUDOPC_KEY=LPC-... npm run laudo:exemplo   (PANEL_URL padrão: http://localhost:3000)
import "dotenv/config";
import type { Laudo } from "../src/lib/laudo-schema";

const key = process.env.LAUDOPC_KEY;
const base = (process.env.PANEL_URL ?? process.env.PUBLIC_URL ?? "http://localhost:3000").replace(/\/+$/, "");
if (!key) {
  console.error("Defina LAUDOPC_KEY (gere em Loja e licença, ou rode o seed com SEED_DEMO=1).");
  process.exit(1);
}

const laudo: Laudo = {
  version: 1,
  agentVersion: "0.1.0-exemplo",
  generatedAt: new Date().toISOString(),
  service: {
    customerName: "Maria Aparecida Souza",
    customerPhone: "11987654321",
    osNumber: String(1000 + Math.floor(Math.random() * 9000)),
    technician: "Carlos",
    complaint: "Notebook muito lento e desligando sozinho quando esquenta.",
  },
  computer: {
    name: "NOTE-MARIA",
    kind: "NOTEBOOK",
    manufacturer: "Dell",
    model: "Inspiron 15 3520",
    serial: "7XK2QH3",
    os: "Windows 11 Home 23H2 (64 bits)",
    osInstalledAt: "2022-03-14T10:00:00-03:00",
    cpu: "Intel Core i5-1135G7 @ 2.40GHz (4 núcleos, 8 threads)",
    ramMb: 8192,
    gpu: ["Intel Iris Xe Graphics"],
    disks: ["HD 1 TB Seagate ST1000LM035 (SATA)"],
  },
  checks: [
    {
      id: "disco",
      title: "Disco (HD)",
      status: "CRITICO",
      summary: "O HD tem setores danificados e está perto de falhar.",
      details: [
        { label: "Saúde (SMART)", value: "Com falhas" },
        { label: "Setores realocados", value: "184" },
        { label: "Setores pendentes", value: "12" },
        { label: "Horas ligado", value: "11.240 h" },
      ],
      recommendation: "Trocar por SSD e copiar os arquivos o quanto antes, para não perder dados.",
    },
    {
      id: "temperatura",
      title: "Temperatura sob carga",
      status: "ATENCAO",
      summary: "O processador chegou a 96 °C no teste de carga.",
      details: [
        { label: "Em repouso", value: "58 °C" },
        { label: "Máxima no teste", value: "96 °C" },
        { label: "Redução de velocidade (throttling)", value: "Sim" },
      ],
      recommendation: "Limpeza interna e troca da pasta térmica.",
    },
    {
      id: "bateria",
      title: "Bateria",
      status: "ATENCAO",
      summary: "A bateria guarda 61% da carga original.",
      details: [
        { label: "Capacidade original", value: "42.000 mWh" },
        { label: "Capacidade atual", value: "25.620 mWh" },
        { label: "Ciclos", value: "412" },
      ],
    },
    {
      id: "eventos",
      title: "Travamentos e telas azuis (30 dias)",
      status: "ATENCAO",
      summary: "2 telas azuis e 5 desligamentos inesperados.",
      details: [
        { label: "Telas azuis", value: "2 (CRITICAL_PROCESS_DIED)" },
        { label: "Desligamentos inesperados", value: "5" },
      ],
    },
    { id: "memoria", title: "Memória RAM", status: "OK", summary: "8 GB, sem erros.", details: [] },
    { id: "rede", title: "Rede e Wi-Fi", status: "OK", summary: "Wi-Fi conectado, internet funcionando.", details: [] },
    { id: "teclado", title: "Teclado", status: "NAO_TESTADO", summary: "Teste pulado pelo técnico.", details: [] },
  ],
  budget: {
    items: [
      {
        priority: "URGENTE",
        title: "SSD 480 GB + cópia dos arquivos",
        reason: "O HD está falhando.",
        benefit: "Computador até 5x mais rápido e seus arquivos em segurança.",
        priceCents: 34900,
        removedAtStore: false,
      },
      {
        priority: "RECOMENDADO",
        title: "Limpeza interna e pasta térmica",
        reason: "Superaquecimento a 96 °C.",
        benefit: "Para de desligar sozinho e dura mais.",
        priceCents: 12000,
        removedAtStore: false,
      },
      {
        priority: "PLANO",
        title: "Bateria nova",
        reason: "Bateria com 61% da capacidade.",
        priceCents: 28000,
        removedAtStore: true,
      },
      { priority: "OPCIONAL", title: "Memória extra 8 GB", benefit: "Mais programas abertos ao mesmo tempo.", priceCents: 19000, removedAtStore: false },
    ],
    note: "Orçamento válido por 7 dias.",
  },
};

async function main() {
  const res = await fetch(`${base}/api/v1/laudos`, {
    method: "POST",
    headers: { "content-type": "application/json", authorization: `Bearer ${key}` },
    body: JSON.stringify(laudo),
  });
  console.log(res.status, JSON.stringify(await res.json(), null, 2));
  if (!res.ok) process.exitCode = 1;
}

main().catch((e) => {
  console.error(e);
  process.exitCode = 1;
});
