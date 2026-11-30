"use client";

import { useActionState } from "react";
import { ActionForm } from "@/components/action-form";
import { CopyButton } from "@/components/copy-button";
import { Button, Field, FormMessage, Input } from "@/components/ui";
import { createStore } from "./actions";

export function NewStoreForm() {
  const [state, action, pending] = useActionState(createStore, undefined);
  const e = state?.errors;
  const c = state?.created;
  const summary = c && `Painel: ${location.origin}/login\nE-mail: ${c.email}\nSenha: ${c.password}\nChave do programa: ${c.licenseKey}`;
  return (
    <div className="space-y-4">
      {c && (
        <div className="rounded-lg border border-amber-300 bg-amber-50 p-4 text-sm">
          <p className="font-medium text-amber-900">Loja {c.store} criada. Envie ao dono (não aparece de novo):</p>
          <pre className="my-2 font-mono whitespace-pre-wrap text-slate-900">{summary}</pre>
          <CopyButton text={summary!} label="Copiar dados" />
        </div>
      )}
      <ActionForm action={action} className="grid gap-4 sm:grid-cols-2">
        <Field label="Nome da loja" htmlFor="name" errors={e?.name}>
          <Input id="name" name="name" required maxLength={80} />
        </Field>
        <Field label="Cidade" htmlFor="city" errors={e?.city}>
          <Input id="city" name="city" maxLength={80} />
        </Field>
        <Field label="WhatsApp da loja" htmlFor="whatsapp" errors={e?.whatsapp}>
          <Input id="whatsapp" name="whatsapp" inputMode="tel" />
        </Field>
        <input type="hidden" name="footerNote" value="" />
        <div />
        <Field label="Nome do dono" htmlFor="ownerName" errors={e?.ownerName}>
          <Input id="ownerName" name="ownerName" required maxLength={80} />
        </Field>
        <Field label="E-mail do dono" htmlFor="ownerEmail" errors={e?.ownerEmail}>
          <Input id="ownerEmail" name="ownerEmail" type="email" required />
        </Field>
        <div className="space-y-3 sm:col-span-2">
          <FormMessage state={state?.ok ? undefined : state} />
          <Button type="submit" disabled={pending}>
            {pending ? "Criando…" : "Criar loja"}
          </Button>
        </div>
      </ActionForm>
    </div>
  );
}
