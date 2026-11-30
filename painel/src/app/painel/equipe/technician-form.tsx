"use client";

import { useActionState } from "react";
import { ActionForm } from "@/components/action-form";
import { CopyButton } from "@/components/copy-button";
import { Button, Field, FormMessage, Input } from "@/components/ui";
import { addTechnician } from "./actions";

export function TechnicianForm() {
  const [state, action, pending] = useActionState(addTechnician, undefined);
  return (
    <div className="space-y-4">
      {state?.password && (
        <div className="rounded-lg border border-amber-300 bg-amber-50 p-4 text-sm">
          <p className="font-medium text-amber-900">Conta criada. Passe estes dados ao técnico (a senha não aparece de novo):</p>
          <p className="mt-2">E-mail: <strong>{state.email}</strong></p>
          <p className="mb-2">Senha: <strong className="font-mono">{state.password}</strong></p>
          <CopyButton text={`E-mail: ${state.email}\nSenha: ${state.password}`} label="Copiar dados" />
        </div>
      )}
      <ActionForm action={action} className="grid gap-4 sm:grid-cols-[1fr_1fr_auto] sm:items-end">
        <Field label="Nome" htmlFor="name" errors={state?.errors?.name}>
          <Input id="name" name="name" required maxLength={80} />
        </Field>
        <Field label="E-mail" htmlFor="email" errors={state?.errors?.email}>
          <Input id="email" name="email" type="email" required />
        </Field>
        <Button type="submit" disabled={pending}>
          {pending ? "Criando…" : "Adicionar técnico"}
        </Button>
        <div className="sm:col-span-3">
          <FormMessage state={state?.ok ? undefined : state} />
        </div>
      </ActionForm>
    </div>
  );
}
