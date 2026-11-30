import type { Metadata } from "next";
import { Card, PageHeader } from "@/components/ui";
import { PasswordForm } from "@/app/painel/senha/password-form";

export const metadata: Metadata = { title: "Minha senha" };

export default function SenhaPage() {
  return (
    <>
      <PageHeader title="Minha senha" />
      <Card className="max-w-md">
        <PasswordForm />
      </Card>
    </>
  );
}
