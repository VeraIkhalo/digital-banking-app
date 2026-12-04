import type { Metadata } from "next";
import "./globals.css";

export const metadata: Metadata = {
  title: "Mini Digital Bank",
  description: "Portfolio project: ASP.NET Core banking API with a Next.js frontend",
};

export default function RootLayout({ children }: Readonly<{ children: React.ReactNode }>) {
  return (
    <html lang="en">
      <body suppressHydrationWarning className="min-h-screen bg-slate-50 text-slate-900 antialiased">{children}</body>
    </html>
  );
}
