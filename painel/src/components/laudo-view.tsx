import { formatDate, formatDateTime, formatMoney, formatPhone, formatRam, whatsappLink } from "@/lib/format";
import type { Laudo, LaudoCheck } from "@/lib/laudo-schema";
import { CheckBadge, PriorityBadge } from "./status";

// Detalhe que o programa manda como texto (um caractere por trecho lido do disco, ver Regras.MapaDisco):
// o = normal, s = lento, x = erro de leitura, . = não lido.
const DISK_MAP_LABEL = "Mapa do disco";
const MAP_COLORS: Record<string, string> = { o: "bg-emerald-300", s: "bg-amber-400", x: "bg-red-600", ".": "bg-slate-200" };

function DiskMap({ map }: { map: string }) {
  return (
    <div className="max-w-md">
      <div className="grid grid-cols-30 gap-0.5" role="img" aria-label="Mapa do disco">
        {[...map].map((c, i) => (
          <span key={i} className={`aspect-square rounded-xs ${MAP_COLORS[c]}`} />
        ))}
      </div>
      <p className="mt-1.5 flex flex-wrap gap-x-3 text-xs text-slate-500">
        {[
          ["o", "normal"],
          ["s", "lento"],
          ["x", "erro de leitura"],
        ].map(([c, label]) => (
          <span key={c} className="flex items-center gap-1">
            <span className={`size-2.5 rounded-xs ${MAP_COLORS[c]}`} />
            {label}
          </span>
        ))}
      </p>
    </div>
  );
}

type Item = {
  id: string;
  priority: "URGENTE" | "RECOMENDADO" | "PLANO" | "OPCIONAL";
  title: string;
  reason: string | null;
  benefit: string | null;
  priceCents: number;
  status: "PROPOSTO" | "REMOVIDO_LOJA" | "APROVADO" | "RECUSADO";
};

export type LaudoViewProps = {
  store: { name: string; city: string | null; whatsapp: string | null; footerNote: string | null };
  laudo: Laudo;
  items: Item[];
  osNumber: string | null;
};

const ORDER: Record<LaudoCheck["status"], number> = { CRITICO: 0, ATENCAO: 1, OK: 2, NAO_TESTADO: 3 };

// Laudo como o cliente vê (celular primeiro). Usado na página pública e no painel.
export function LaudoView({ store, laudo, items, osNumber }: LaudoViewProps) {
  const checks = [...laudo.checks].sort((a, b) => ORDER[a.status] - ORDER[b.status]);
  const critical = checks.filter((c) => c.status === "CRITICO").length;
  const attention = checks.filter((c) => c.status === "ATENCAO").length;
  const offered = items.filter((i) => i.status !== "REMOVIDO_LOJA");
  const refusedUrgent = items.filter((i) => i.status === "REMOVIDO_LOJA" && i.priority === "URGENTE");
  const total = offered.reduce((sum, i) => sum + i.priceCents, 0);
  const c = laudo.computer;
  const specs = [
    ["Equipamento", [c.manufacturer, c.model].filter(Boolean).join(" ") || null],
    ["Sistema", c.os],
    ["Windows instalado em", c.osInstalledAt ? formatDate(c.osInstalledAt) : null],
    ["Processador", c.cpu],
    ["Memória RAM", formatRam(c.ramMb)],
    ["Placa de vídeo", c.gpu.join(", ") || null],
    ["Armazenamento", c.disks.join(" · ") || null],
    ["Número de série", c.serial],
  ].filter((s): s is [string, string] => !!s[1]);

  return (
    <article className="space-y-6">
      <header className="rounded-xl bg-brand-900 p-5 text-white">
        <p className="text-sm text-brand-200">Laudo técnico · {store.name}</p>
        <h1 className="mt-1 text-2xl font-semibold">{laudo.service.customerName}</h1>
        <p className="mt-1 text-sm text-brand-100">
          {formatDateTime(laudo.generatedAt)}
          {osNumber && ` · OS ${osNumber}`}
          {laudo.service.technician && ` · Técnico: ${laudo.service.technician}`}
        </p>
        <div className="mt-4 rounded-lg bg-white/10 p-3 text-sm">
          {critical > 0 ? (
            <p>
              <strong>{critical} {critical === 1 ? "problema crítico" : "problemas críticos"}</strong>
              {attention > 0 && ` e ${attention} ${attention === 1 ? "ponto" : "pontos"} de atenção`}. Veja abaixo o que
              foi encontrado e o que recomendamos.
            </p>
          ) : attention > 0 ? (
            <p>
              <strong>{attention} {attention === 1 ? "ponto" : "pontos"} de atenção</strong>, nenhum problema crítico.
            </p>
          ) : (
            <p>
              <strong>Nenhum problema encontrado</strong> nos testes realizados.
            </p>
          )}
        </div>
      </header>

      {laudo.service.complaint && (
        <Section title="Relato do cliente">
          <p className="whitespace-pre-line text-slate-700">{laudo.service.complaint}</p>
        </Section>
      )}

      <Section title="O que foi verificado">
        <ul className="divide-y divide-slate-100">
          {checks.map((check) => (
            <li key={check.id} className="py-4 first:pt-0 last:pb-0">
              <details open={check.status === "CRITICO" || check.status === "ATENCAO"}>
                <summary className="flex cursor-pointer list-none items-start justify-between gap-3">
                  <span>
                    <span className="block font-medium text-slate-900">{check.title}</span>
                    <span className="block text-sm text-slate-600">{check.summary}</span>
                  </span>
                  <CheckBadge status={check.status} />
                </summary>
                {(check.details.length > 0 || check.recommendation) && (
                  <div className="mt-3 space-y-3">
                    {check.details.length > 0 && (
                      <dl className="grid grid-cols-1 gap-x-4 gap-y-1 rounded-lg bg-slate-50 p-3 text-sm sm:grid-cols-[auto_1fr]">
                        {check.details.map((d, i) => (
                          <div key={i} className="contents">
                            <dt className="text-slate-500">{d.label}</dt>
                            <dd className="mb-1 text-slate-800 sm:mb-0">
                              {d.label === DISK_MAP_LABEL && /^[osx.]+$/.test(d.value) ? <DiskMap map={d.value} /> : d.value}
                            </dd>
                          </div>
                        ))}
                      </dl>
                    )}
                    {check.recommendation && (
                      <p className="text-sm text-slate-700">
                        <strong>Recomendação:</strong> {check.recommendation}
                      </p>
                    )}
                  </div>
                )}
              </details>
            </li>
          ))}
        </ul>
      </Section>

      {(offered.length > 0 || refusedUrgent.length > 0) && (
        <Section title="Orçamento">
          <ul className="space-y-3">
            {offered.map((item) => (
              <li key={item.id} className="rounded-lg border border-slate-200 p-3">
                <div className="flex items-start justify-between gap-3">
                  <div>
                    <PriorityBadge priority={item.priority} />
                    <p className="mt-1 font-medium text-slate-900">{item.title}</p>
                  </div>
                  <p className="font-semibold whitespace-nowrap text-slate-900">{formatMoney(item.priceCents)}</p>
                </div>
                {item.reason && <p className="mt-1 text-sm text-slate-600">{item.reason}</p>}
                {item.benefit && <p className="mt-1 text-sm text-emerald-800">{item.benefit}</p>}
              </li>
            ))}
          </ul>
          {offered.length > 0 && (
            <p className="mt-4 flex justify-between border-t border-slate-200 pt-3 text-lg font-semibold">
              <span>Total</span>
              <span>{formatMoney(total)}</span>
            </p>
          )}
          {laudo.budget.note && <p className="mt-3 text-sm whitespace-pre-line text-slate-600">{laudo.budget.note}</p>}
          {refusedUrgent.length > 0 && (
            <div className="mt-4 rounded-lg border border-red-200 bg-red-50 p-3 text-sm text-red-900">
              <p className="font-medium">Serviços urgentes não realizados a pedido do cliente:</p>
              <ul className="mt-1 list-disc pl-5">
                {refusedUrgent.map((i) => (
                  <li key={i.id}>{i.title}</li>
                ))}
              </ul>
            </div>
          )}
        </Section>
      )}

      {specs.length > 0 && (
        <Section title="Ficha do computador">
          <dl className="grid grid-cols-1 gap-x-4 gap-y-2 text-sm sm:grid-cols-[auto_1fr]">
            {specs.map(([label, value]) => (
              <div key={label} className="contents">
                <dt className="text-slate-500">{label}</dt>
                <dd className="mb-2 text-slate-800 sm:mb-0">{value}</dd>
              </div>
            ))}
          </dl>
        </Section>
      )}

      <footer className="space-y-2 rounded-xl border border-slate-200 bg-white p-5 text-sm text-slate-600">
        <p className="font-medium text-slate-900">
          {store.name}
          {store.city && ` · ${store.city}`}
        </p>
        {store.footerNote && <p className="whitespace-pre-line">{store.footerNote}</p>}
        {store.whatsapp && (
          <a
            href={whatsappLink(store.whatsapp, `Olá! Sobre o laudo de ${laudo.service.customerName}`)}
            className="no-print inline-flex min-h-10 items-center rounded-lg bg-emerald-600 px-4 font-medium text-white hover:bg-emerald-700"
          >
            Falar no WhatsApp · {formatPhone(store.whatsapp)}
          </a>
        )}
        <p className="pt-2 text-xs text-slate-400">
          Laudo gerado pelo LaudoPC {laudo.agentVersion}. Os testes só leem informações do computador e não alteram nada.
        </p>
      </footer>
    </article>
  );
}

function Section({ title, children }: { title: string; children: React.ReactNode }) {
  return (
    <section className="rounded-xl border border-slate-200 bg-white p-5">
      <h2 className="mb-4 text-lg font-semibold text-slate-900">{title}</h2>
      {children}
    </section>
  );
}
