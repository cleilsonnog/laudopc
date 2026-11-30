"use client";

import { useEffect, useRef, useTransition, type ComponentProps, type FormEvent } from "react";

const CONTROLS = "input:not([type=hidden]), select, textarea";

// O <form action> do React 19 limpa os campos ao terminar a action, e o técnico
// perderia o que digitou quando há erro de validação. Este form envia sem limpar.
export function ActionForm({
  action,
  ...props
}: Omit<ComponentProps<"form">, "action" | "onSubmit"> & {
  action: (formData: FormData) => void;
}) {
  const [pending, startTransition] = useTransition();
  const formRef = useRef<HTMLFormElement | null>(null);
  const submitted = useRef(false);

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const formData = new FormData(event.currentTarget);
    formRef.current = event.currentTarget; // guardado aqui: a ref do form fica livre para quem usa
    submitted.current = true;
    startTransition(() => action(formData));
  }

  // Ao voltar com erro, leva ao primeiro campo errado: em formulário longo no celular ele
  // costuma estar fora da tela, e a mensagem do fim ("confira os campos") não diz onde.
  useEffect(() => {
    const form = formRef.current;
    if (pending || !submitted.current || !form) return;
    submitted.current = false;

    for (const el of form.querySelectorAll("[aria-invalid]")) el.removeAttribute("aria-invalid");
    const invalid = [...form.querySelectorAll<HTMLElement>("[data-invalid]")];
    for (const field of invalid) {
      for (const el of field.querySelectorAll(CONTROLS)) el.setAttribute("aria-invalid", "true");
    }
    // Campo escondido (ex.: os do cadastro completo no modo rápido) não recebe foco.
    const visible = (el: HTMLElement) => el.getClientRects().length > 0;
    const target = invalid
      .map((f) => f.querySelector<HTMLElement>(CONTROLS))
      .find((el): el is HTMLElement => !!el && visible(el));
    if (target) {
      target.focus({ preventScroll: true });
      target.scrollIntoView({ block: "center", behavior: "smooth" });
      return;
    }
    // Erro sem campo (ex.: "nenhum item"): mostra a mensagem do formulário, se estiver fora da tela.
    const message = form.querySelector<HTMLElement>("[data-form-message]");
    if (message && visible(message)) message.scrollIntoView({ block: "nearest", behavior: "smooth" });
  }, [pending]);

  return <form onSubmit={handleSubmit} {...props} />;
}
