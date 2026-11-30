"use client";

import { Button } from "@/components/ui";

export function DeleteServiceButton({ action }: { action: () => Promise<void> }) {
  return (
    <form
      action={action}
      onSubmit={(e) => {
        if (!confirm("Apagar este serviço da tabela?")) e.preventDefault();
      }}
    >
      <Button variant="ghost" className="text-red-700">
        Apagar serviço
      </Button>
    </form>
  );
}
