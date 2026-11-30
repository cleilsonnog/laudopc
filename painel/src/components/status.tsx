import { BUDGET_PRIORITY_LABEL, CHECK_STATUS_LABEL, type CheckStatus } from "@/lib/laudo-schema";
import { Badge, type Tone } from "./ui";

const STATUS_TONE: Record<CheckStatus, Tone> = { OK: "green", ATENCAO: "amber", CRITICO: "red", NAO_TESTADO: "slate" };
const PRIORITY_TONE: Record<keyof typeof BUDGET_PRIORITY_LABEL, Tone> = {
  URGENTE: "red",
  RECOMENDADO: "amber",
  PLANO: "blue",
  OPCIONAL: "slate",
};

export function CheckBadge({ status }: { status: CheckStatus }) {
  return <Badge tone={STATUS_TONE[status]}>{CHECK_STATUS_LABEL[status]}</Badge>;
}

export function PriorityBadge({ priority }: { priority: keyof typeof BUDGET_PRIORITY_LABEL }) {
  return <Badge tone={PRIORITY_TONE[priority]}>{BUDGET_PRIORITY_LABEL[priority]}</Badge>;
}

// Resumo do laudo numa linha: "2 críticos · 1 atenção" ou "Tudo em ordem".
export function HealthSummary({ critical, attention }: { critical: number; attention: number }) {
  if (!critical && !attention) return <Badge tone="green">Tudo em ordem</Badge>;
  return (
    <span className="inline-flex flex-wrap gap-1">
      {critical > 0 && <Badge tone="red">{critical} {critical === 1 ? "crítico" : "críticos"}</Badge>}
      {attention > 0 && <Badge tone="amber">{attention} atenção</Badge>}
    </span>
  );
}
