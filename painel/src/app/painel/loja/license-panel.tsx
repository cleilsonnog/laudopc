"use client";

import { useActionState } from "react";
import { CopyButton } from "@/components/copy-button";
import { Button } from "@/components/ui";
import { createLicense, revokeLicense } from "./actions";

type License = { id: string; keyHint: string; createdAt: string; lastUsedAt: string | null };

export function LicensePanel({ licenses }: { licenses: License[] }) {
  const [state, action, pending] = useActionState(createLicense, undefined);
  return (
    <div className="space-y-4">
      {state?.key && (
        <div className="rounded-lg border border-amber-300 bg-amber-50 p-4">
          <p className="text-sm font-medium text-amber-900">Chave nova. Anote ou copie agora: ela não aparece de novo.</p>
          <p className="my-2 font-mono text-lg tracking-wide break-all text-slate-900">{state.key}</p>
          <CopyButton text={state.key} label="Copiar chave" />
        </div>
      )}
      {state?.message && <p className="rounded-lg bg-red-50 px-3 py-2 text-sm text-red-800">{state.message}</p>}

      {licenses.length === 0 ? (
        <p className="text-sm text-slate-500">Nenhuma chave ativa. Gere uma para colocar no programa.</p>
      ) : (
        <ul className="divide-y divide-slate-100 rounded-lg border border-slate-200">
          {licenses.map((l) => (
            <li key={l.id} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2 text-sm">
              <span>
                <span className="font-mono">LPC-•••••-•••••-•••••-{l.keyHint}</span>
                <span className="block text-slate-500">
                  Criada em {l.createdAt}
                  {l.lastUsedAt ? ` · último laudo em ${l.lastUsedAt}` : " · nunca usada"}
                </span>
              </span>
              <form
                action={revokeLicense.bind(null, l.id)}
                onSubmit={(e) => {
                  if (!confirm("Revogar esta chave? O programa que usa ela para de enviar laudos.")) e.preventDefault();
                }}
              >
                <Button variant="ghost" className="text-red-700">
                  Revogar
                </Button>
              </form>
            </li>
          ))}
        </ul>
      )}
      <form action={action}>
        <Button type="submit" variant="secondary" disabled={pending}>
          {pending ? "Gerando…" : "Gerar chave nova"}
        </Button>
      </form>
    </div>
  );
}
