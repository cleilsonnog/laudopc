"use client";

import { useActionState, useEffect, useRef } from "react";
import { ActionForm } from "@/components/action-form";
import { Button, Field, FormMessage, Input } from "@/components/ui";
import { SUGGESTION_CODES, SUGGESTIONS } from "@/lib/servicos";
import { saveService } from "./actions";

export type ServiceRow = { id: string; code: string | null; title: string; benefit: string | null; price: string };

const selectStyles =
  "block w-full min-h-10 rounded-lg border border-slate-300 bg-white px-3 text-base text-slate-900 sm:text-sm focus:border-brand-600 focus:outline-none focus:ring-2 focus:ring-brand-600/20";

// Sem `service`: adiciona. Com `service`: altera aquele serviço.
export function ServiceForm({ service }: { service?: ServiceRow }) {
  const [state, action, pending] = useActionState(saveService, undefined);
  const e = state?.errors;
  const formRef = useRef<HTMLFormElement>(null);
  const p = service ? `s-${service.id}-` : "novo-";

  // Depois de adicionar, limpa o formulário para o próximo serviço.
  useEffect(() => {
    if (state?.ok && !service) formRef.current?.reset();
  }, [state, service]);

  return (
    <ActionForm action={action} ref={formRef} className="space-y-4">
      {service && <input type="hidden" name="id" value={service.id} />}
      <div className="grid gap-4 sm:grid-cols-[1fr_10rem]">
        <Field label="Serviço" htmlFor={`${p}title`} errors={e?.title}>
          <Input id={`${p}title`} name="title" defaultValue={service?.title} required maxLength={120} placeholder="Ex.: Formatação com backup" />
        </Field>
        <Field label="Preço (R$)" htmlFor={`${p}price`} errors={e?.price}>
          <Input id={`${p}price`} name="price" inputMode="decimal" defaultValue={service?.price} required placeholder="Ex.: 150,00" />
        </Field>
      </div>
      <Field
        label="Sugerir automaticamente quando o diagnóstico achar"
        htmlFor={`${p}code`}
        errors={e?.code}
        hint="O programa já coloca este serviço no orçamento quando encontra o problema. O técnico pode mudar antes de mostrar ao cliente."
      >
        <select id={`${p}code`} name="code" defaultValue={service?.code ?? ""} className={selectStyles}>
          <option value="">Nunca (o técnico adiciona quando quiser)</option>
          {SUGGESTION_CODES.map((code) => (
            <option key={code} value={code}>
              {SUGGESTIONS[code].when}
            </option>
          ))}
        </select>
      </Field>
      <Field label="Benefício para o cliente" htmlFor={`${p}benefit`} errors={e?.benefit} hint="Aparece no laudo, abaixo do serviço. Opcional.">
        <Input id={`${p}benefit`} name="benefit" defaultValue={service?.benefit ?? ""} maxLength={400} />
      </Field>
      <FormMessage state={state} />
      <Button type="submit" disabled={pending}>
        {pending ? "Salvando…" : service ? "Salvar" : "Adicionar serviço"}
      </Button>
    </ActionForm>
  );
}
