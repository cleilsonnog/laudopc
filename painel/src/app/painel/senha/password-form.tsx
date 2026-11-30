"use client";

import { useActionState } from "react";
import { ActionForm } from "@/components/action-form";
import { PasswordInput } from "@/components/password-input";
import { Button, Field, FormMessage } from "@/components/ui";
import { changePassword } from "./actions";

export function PasswordForm() {
  const [state, action, pending] = useActionState(changePassword, undefined);
  const e = state?.errors;
  return (
    <ActionForm action={action} className="space-y-4">
      <Field label="Senha atual" htmlFor="current" errors={e?.current}>
        <PasswordInput id="current" name="current" autoComplete="current-password" required />
      </Field>
      <Field label="Nova senha" htmlFor="next" errors={e?.next} hint="Pelo menos 10 caracteres.">
        <PasswordInput id="next" name="next" autoComplete="new-password" required minLength={10} />
      </Field>
      <Field label="Repita a nova senha" htmlFor="confirm" errors={e?.confirm}>
        <PasswordInput id="confirm" name="confirm" autoComplete="new-password" required />
      </Field>
      <FormMessage state={state} />
      <Button type="submit" disabled={pending}>
        {pending ? "Salvando…" : "Trocar senha"}
      </Button>
    </ActionForm>
  );
}
