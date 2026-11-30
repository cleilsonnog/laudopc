"use client";

import { useState, type ComponentProps } from "react";
import { Input } from "./ui";

export function PasswordInput(props: Omit<ComponentProps<"input">, "type">) {
  const [show, setShow] = useState(false);
  return (
    <div className="relative">
      <Input {...props} type={show ? "text" : "password"} className="pr-20" />
      <button
        type="button"
        onClick={() => setShow((s) => !s)}
        className="absolute inset-y-0 right-0 px-3 text-sm text-slate-600 hover:text-slate-900"
        aria-label={show ? "Esconder senha" : "Mostrar senha"}
      >
        {show ? "Esconder" : "Mostrar"}
      </button>
    </div>
  );
}
