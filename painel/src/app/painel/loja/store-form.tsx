"use client";

import { useActionState } from "react";
import { ActionForm } from "@/components/action-form";
import { Button, Field, FormMessage, Input, Textarea } from "@/components/ui";
import { saveStore } from "./actions";

type Store = { name: string; city: string | null; whatsapp: string | null; footerNote: string | null };

export function StoreForm({ store }: { store: Store }) {
  const [state, action, pending] = useActionState(saveStore, undefined);
  const e = state?.errors;
  return (
    <ActionForm action={action} className="space-y-4">
      <Field label="Nome da loja" htmlFor="name" errors={e?.name}>
        <Input id="name" name="name" defaultValue={store.name} required maxLength={80} />
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field label="Cidade" htmlFor="city" errors={e?.city}>
          <Input id="city" name="city" defaultValue={store.city ?? ""} maxLength={80} />
        </Field>
        <Field label="WhatsApp da loja" htmlFor="whatsapp" errors={e?.whatsapp} hint="O cliente fala com a loja por este número.">
          <Input id="whatsapp" name="whatsapp" inputMode="tel" defaultValue={store.whatsapp ?? ""} placeholder="(11) 91234-5678" />
        </Field>
      </div>
      <Field label="Rodapé do laudo" htmlFor="footerNote" errors={e?.footerNote} hint="Endereço, horário, garantia. Até 300 caracteres.">
        <Textarea id="footerNote" name="footerNote" defaultValue={store.footerNote ?? ""} maxLength={300} />
      </Field>
      <FormMessage state={state} />
      <Button type="submit" disabled={pending}>
        {pending ? "Salvando…" : "Salvar"}
      </Button>
    </ActionForm>
  );
}
