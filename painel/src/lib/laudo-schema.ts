import { z } from "zod";

// Contrato do laudo que o programa (agente Windows) envia ao painel.
// Mudança incompatível = nova `version`; o painel aceita as versões listadas aqui.
// Documentado em docs/api-laudo.md.

const text = (max: number) => z.string().trim().max(max);
const optText = (max: number) => text(max).optional().nullable();

export const CHECK_STATUS = ["OK", "ATENCAO", "CRITICO", "NAO_TESTADO"] as const;
export const BUDGET_PRIORITY = ["URGENTE", "RECOMENDADO", "PLANO", "OPCIONAL"] as const;

export const CHECK_STATUS_LABEL: Record<(typeof CHECK_STATUS)[number], string> = {
  OK: "Em ordem",
  ATENCAO: "Atenção",
  CRITICO: "Crítico",
  NAO_TESTADO: "Não testado",
};

export const BUDGET_PRIORITY_LABEL: Record<(typeof BUDGET_PRIORITY)[number], string> = {
  URGENTE: "Urgente",
  RECOMENDADO: "Recomendado",
  PLANO: "Planejar",
  OPCIONAL: "Opcional",
};

const detail = z.object({ label: text(80).min(1), value: text(300) });

// Cada etapa da análise (disco, bateria, temperatura, eventos...) vira uma verificação.
// O formato é genérico para o painel mostrar etapas novas sem precisar de atualização.
const check = z.object({
  id: text(40).min(1),
  title: text(80).min(1),
  status: z.enum(CHECK_STATUS),
  summary: text(400),
  details: z.array(detail).max(60).default([]),
  recommendation: optText(400),
});

const budgetItem = z.object({
  priority: z.enum(BUDGET_PRIORITY),
  title: text(120).min(1),
  reason: optText(400),
  benefit: optText(400),
  priceCents: z.number().int().min(0).max(100_000_000),
  // O técnico tirou o item na lixeira porque o cliente recusou no balcão.
  removedAtStore: z.boolean().default(false),
});

export const laudoSchema = z.object({
  version: z.literal(1),
  agentVersion: text(20).min(1),
  generatedAt: z.iso.datetime({ offset: true }),
  service: z.object({
    customerName: text(120).min(1, "Informe o nome do cliente"),
    customerPhone: optText(30),
    osNumber: optText(40),
    technician: optText(80),
    complaint: optText(600),
  }),
  computer: z.object({
    name: optText(80),
    kind: z.enum(["DESKTOP", "NOTEBOOK", "OUTRO"]).default("OUTRO"),
    manufacturer: optText(80),
    model: optText(120),
    serial: optText(80),
    os: optText(120),
    osInstalledAt: z.iso.datetime({ offset: true }).optional().nullable(),
    cpu: optText(160),
    ramMb: z.number().int().min(0).max(16_777_216).optional().nullable(),
    gpu: z.array(text(160)).max(8).default([]),
    disks: z.array(text(200)).max(16).default([]),
  }),
  checks: z.array(check).max(40),
  budget: z.object({
    items: z.array(budgetItem).max(60).default([]),
    note: optText(600),
  }),
});

export type Laudo = z.infer<typeof laudoSchema>;
export type LaudoCheck = Laudo["checks"][number];
export type CheckStatus = (typeof CHECK_STATUS)[number];
