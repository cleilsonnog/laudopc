// Ilustrações da página de venda, feitas em HTML/CSS (sem imagens) com os mesmos dados do laudo de exemplo.

const dot = { OK: "bg-emerald-400", ATENCAO: "bg-amber-400", CRITICO: "bg-red-500", NAO: "bg-slate-500" };

// Janela do programa analisando + celular com o laudo pronto.
export function HeroMockup() {
  const steps: [string, keyof typeof dot | "RUN", string][] = [
    ["Ficha do computador", "OK", "Dell Inspiron 15 3520"],
    ["Discos e saúde (SMART)", "CRITICO", "184 setores realocados"],
    ["Espaço livre", "ATENCAO", "28,9 GB livres"],
    ["Memória RAM", "ATENCAO", "4 GB para o Windows 11"],
    ["Bateria", "ATENCAO", "61% da carga original"],
    ["Travamentos (30 dias)", "RUN", "Lendo o registro do Windows..."],
  ];
  return (
    <div className="relative mx-auto w-full max-w-xl lg:max-w-none" aria-hidden="true">
      {/* Janela do programa */}
      <div className="overflow-hidden rounded-xl border border-white/10 bg-slate-900/80 shadow-2xl shadow-brand-950/60 ring-1 ring-white/5 backdrop-blur">
        <div className="flex items-center gap-2 border-b border-white/10 px-4 py-2.5">
          <span className="size-2.5 rounded-full bg-white/15" />
          <span className="size-2.5 rounded-full bg-white/15" />
          <span className="size-2.5 rounded-full bg-white/15" />
          <span className="ml-2 text-xs text-slate-400">LaudoPC · Análise do computador</span>
        </div>
        <ul className="divide-y divide-white/5 px-4 py-2 text-[13px]">
          {steps.map(([title, status, result]) => (
            <li key={title} className="grid grid-cols-[1fr_auto] items-center gap-3 py-2 sm:grid-cols-[180px_1fr_auto]">
              <span className="text-slate-200">{title}</span>
              <span className="hidden truncate text-slate-400 sm:block">{result}</span>
              {status === "RUN" ? (
                <span className="relative h-1.5 w-16 overflow-hidden rounded-full bg-white/10">
                  <span className="scan absolute inset-y-0 left-0 w-1/3 rounded-full bg-brand-400" />
                </span>
              ) : (
                <span className={`size-2.5 justify-self-end rounded-full ${dot[status]}`} />
              )}
            </li>
          ))}
        </ul>
        <div className="flex items-center justify-between border-t border-white/10 px-4 py-3">
          <span className="text-xs text-slate-400">Etapa 6 de 6</span>
          <span className="rounded-md bg-brand-600 px-3 py-1.5 text-xs font-medium text-white">Gerar laudo</span>
        </div>
      </div>

      {/* Celular com o laudo */}
      <div className="float absolute -right-2 -bottom-24 w-44 rounded-[2rem] border border-white/15 bg-slate-950 p-1.5 shadow-2xl shadow-black/50 sm:-right-8 sm:w-48">
        <div className="overflow-hidden rounded-[1.6rem] bg-slate-50">
          <div className="bg-brand-900 px-3 pt-5 pb-3 text-white">
            <p className="text-[9px] text-brand-200">Laudo técnico · Sua Loja</p>
            <p className="text-sm font-semibold">Maria Souza</p>
            <p className="mt-2 rounded-md bg-white/10 px-2 py-1.5 text-[9px] leading-tight font-medium">
              2 problemas críticos e 3 pontos de atenção
            </p>
          </div>
          <div className="space-y-1.5 p-2">
            {[
              ["Disco (HD) 1 TB", "Crítico", "bg-red-100 text-red-800"],
              ["Travamentos", "Crítico", "bg-red-100 text-red-800"],
              ["Memória RAM", "Atenção", "bg-amber-100 text-amber-800"],
              ["Bateria", "Atenção", "bg-amber-100 text-amber-800"],
            ].map(([t, s, c]) => (
              <div key={t} className="flex items-center justify-between rounded-lg border border-slate-200 bg-white px-2 py-1.5">
                <span className="text-[10px] font-medium text-slate-800">{t}</span>
                <span className={`rounded-full px-1.5 py-0.5 text-[8px] font-semibold ${c}`}>{s}</span>
              </div>
            ))}
            <div className="rounded-lg bg-emerald-600 py-1.5 text-center text-[9px] font-semibold text-white">Falar no WhatsApp</div>
          </div>
        </div>
      </div>
    </div>
  );
}

export function DiskVisual() {
  const rows = [
    ["Setores realocados", "184", "text-red-600"],
    ["Setores pendentes", "12", "text-red-600"],
    ["Temperatura", "46 °C", "text-slate-700"],
    ["Tempo ligado", "11.240 h", "text-slate-700"],
  ];
  return (
    <div className="rounded-xl border border-slate-200 bg-slate-50 p-3 font-mono text-xs" aria-hidden="true">
      <div className="mb-2 flex items-center justify-between font-sans">
        <span className="font-semibold text-slate-800">HD 1 TB · SATA</span>
        <span className="rounded-full bg-red-100 px-2 py-0.5 text-[11px] font-semibold text-red-800">Crítico</span>
      </div>
      {rows.map(([l, v, c]) => (
        <div key={l} className="flex justify-between border-t border-slate-200/70 py-1.5">
          <span className="text-slate-500">{l}</span>
          <span className={`font-semibold ${c}`}>{v}</span>
        </div>
      ))}
    </div>
  );
}

export function CalendarVisual() {
  const bad: Record<number, string> = { 4: "bg-red-500", 12: "bg-red-500", 17: "bg-amber-400", 19: "bg-amber-400", 25: "bg-red-500", 27: "bg-amber-400" };
  return (
    <div aria-hidden="true">
      <div className="grid grid-cols-10 gap-1.5">
        {Array.from({ length: 30 }, (_, i) => (
          <span key={i} className={`aspect-square rounded-md ${bad[i] ?? "bg-slate-100"}`} />
        ))}
      </div>
      <div className="mt-3 flex gap-4 text-xs text-slate-500">
        <span className="inline-flex items-center gap-1.5">
          <span className="size-2.5 rounded-sm bg-red-500" /> Tela azul
        </span>
        <span className="inline-flex items-center gap-1.5">
          <span className="size-2.5 rounded-sm bg-amber-400" /> Desligou sozinho
        </span>
      </div>
    </div>
  );
}

export function BatteryVisual({ percent = 61 }: { percent?: number }) {
  const r = 34;
  const c = 2 * Math.PI * r;
  return (
    <div className="flex items-center gap-4" aria-hidden="true">
      <svg viewBox="0 0 80 80" className="size-24 -rotate-90">
        <circle cx="40" cy="40" r={r} fill="none" strokeWidth="9" className="stroke-slate-100" />
        <circle
          cx="40"
          cy="40"
          r={r}
          fill="none"
          strokeWidth="9"
          strokeLinecap="round"
          strokeDasharray={`${(percent / 100) * c} ${c}`}
          className="stroke-amber-400"
        />
      </svg>
      <div>
        <p className="text-3xl font-semibold tracking-tight text-slate-900">{percent}%</p>
        <p className="text-sm text-slate-500">da carga original</p>
      </div>
    </div>
  );
}

export function BudgetVisual() {
  const items = [
    ["Urgente", "SSD 480 GB + cópia dos arquivos", "R$ 420", "bg-red-100 text-red-800", false],
    ["Recomendado", "Mais 8 GB de memória", "R$ 210", "bg-amber-100 text-amber-800", false],
    ["Opcional", "Limpeza e pasta térmica", "R$ 120", "bg-slate-100 text-slate-600", true],
  ] as const;
  return (
    <ul className="space-y-2" aria-hidden="true">
      {items.map(([p, t, v, c, removed]) => (
        <li
          key={t}
          className={`flex items-center justify-between gap-3 rounded-lg border px-3 py-2 text-sm ${
            removed ? "border-dashed border-slate-300 bg-slate-50 text-slate-400" : "border-slate-200 bg-white"
          }`}
        >
          <span className="min-w-0">
            <span className={`mr-2 rounded-full px-2 py-0.5 text-[11px] font-semibold ${removed ? "bg-slate-100 text-slate-400" : c}`}>{p}</span>
            <span className={removed ? "line-through" : "text-slate-800"}>{t}</span>
          </span>
          <span className={`shrink-0 font-semibold ${removed ? "line-through" : "text-slate-900"}`}>{v}</span>
        </li>
      ))}
    </ul>
  );
}

// Velocidade do processador segundo a segundo no teste de carga: começa no turbo e cai abaixo do normal
// (notebook com poeira e pasta térmica seca). Ilustração, sem dados reais.
export function LoadVisual() {
  const bars = [150, 152, 148, 140, 124, 108, 96, 88, 82, 78, 74, 72, 71, 70, 70, 69, 70, 70];
  return (
    <div className="rounded-xl border border-slate-200 bg-slate-50 p-3" aria-hidden="true">
      <div className="mb-2 flex items-center justify-between text-xs">
        <span className="font-semibold text-slate-800">Velocidade do processador · 60 s no máximo</span>
        <span className="rounded-full bg-amber-100 px-2 py-0.5 text-[11px] font-semibold text-amber-800">Atenção</span>
      </div>
      <div className="relative flex h-20 items-end gap-1">
        <div className="absolute inset-x-0 border-t border-dashed border-slate-400" style={{ bottom: `${(100 / 160) * 100}%` }} />
        {bars.map((v, i) => (
          <span
            key={i}
            className={`flex-1 rounded-t-sm ${v < 85 ? "bg-amber-400" : "bg-brand-500"}`}
            style={{ height: `${(v / 160) * 100}%` }}
          />
        ))}
      </div>
      <p className="mt-2 text-xs text-slate-600">
        Caiu para <strong className="text-slate-900">70% da velocidade normal</strong>: está esquentando.
      </p>
    </div>
  );
}

// Mapa do disco: trechos lidos do começo ao fim; lentos em amarelo, erro de leitura em vermelho.
export function DiskMapVisual() {
  const slow = new Set([47, 48, 49, 112, 113]);
  const error = new Set([114, 115]);
  return (
    <div className="rounded-xl border border-slate-200 bg-slate-50 p-3" aria-hidden="true">
      <div className="grid grid-cols-30 gap-0.5">
        {Array.from({ length: 150 }, (_, i) => (
          <span
            key={i}
            className={`aspect-square rounded-xs ${error.has(i) ? "bg-red-600" : slow.has(i) ? "bg-amber-400" : "bg-emerald-300"}`}
          />
        ))}
      </div>
      <p className="mt-2 flex flex-wrap gap-x-3 text-xs text-slate-500">
        <span className="flex items-center gap-1"><span className="size-2.5 rounded-xs bg-emerald-300" />normal</span>
        <span className="flex items-center gap-1"><span className="size-2.5 rounded-xs bg-amber-400" />lento</span>
        <span className="flex items-center gap-1"><span className="size-2.5 rounded-xs bg-red-600" />erro de leitura</span>
      </p>
    </div>
  );
}

export function PanelVisual() {
  const rows = [
    ["OS 1042", "Maria Souza", "Abriu há 2 min", "text-emerald-700"],
    ["OS 1041", "Escritório Silva", "Abriu ontem", "text-emerald-700"],
    ["OS 1040", "João Pereira", "Ainda não abriu", "text-slate-400"],
  ];
  return (
    <ul className="divide-y divide-white/10 rounded-xl border border-white/10 bg-white/5 text-sm" aria-hidden="true">
      {rows.map(([os, name, seen, c]) => (
        <li key={os} className="flex items-center justify-between gap-3 px-3 py-2.5">
          <span className="min-w-0 truncate">
            <span className="font-mono text-xs text-brand-300">{os}</span> <span className="text-white">{name}</span>
          </span>
          <span className={`shrink-0 text-xs ${c === "text-slate-400" ? "text-slate-400" : "text-emerald-300"}`}>{seen}</span>
        </li>
      ))}
    </ul>
  );
}
