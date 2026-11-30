"use client";

import { useActionState } from "react";
import { ActionForm } from "@/components/action-form";
import { PasswordInput } from "@/components/password-input";
import { Button, Field, FormMessage, Input } from "@/components/ui";
import { login } from "./actions";

export function LoginForm() {
  const [state, action, pending] = useActionState(login, undefined);
  return (
    <ActionForm action={action} className="space-y-4">
      <Field label="E-mail" htmlFor="email" errors={state?.errors?.email}>
        <Input id="email" name="email" type="email" autoComplete="username" autoCapitalize="none" required />
      </Field>
      <Field label="Senha" htmlFor="password" errors={state?.errors?.password}>
        <PasswordInput id="password" name="password" autoComplete="current-password" required />
      </Field>
      <FormMessage state={state} />
      <Button type="submit" disabled={pending} className="w-full">
        {pending ? "Entrando…" : "Entrar"}
      </Button>
    </ActionForm>
  );
}
