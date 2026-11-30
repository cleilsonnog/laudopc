// Oferta mostrada na página de venda. PROVISÓRIO até a Etapa 4 (checkout InfinitePay):
// preço e condições ainda a decidir.
export const OFERTA = {
  priceCents: 9700,
  // Enquanto o checkout não existe, a compra é combinada pelo WhatsApp de vendas (só dígitos, com DDD).
  salesWhatsapp: process.env.SALES_WHATSAPP?.replace(/\D/g, "") || null,
  includes: [
    "Programa com o nome, o logo e o WhatsApp da sua loja",
    "Use em quantos computadores e pendrives quiser",
    "Painel na nuvem com o histórico de todos os laudos",
    "Link do laudo para o cliente abrir no celular",
    "Atualizações do programa incluídas",
  ],
};
