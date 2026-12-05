// Shared frame for every setup page. Pages with little content can opt out of the minimum height.
export function SetupCard({
  children,
  fullHeight = true,
}: {
  children: React.ReactNode;
  fullHeight?: boolean;
}) {
  return (
    <main className="mx-auto max-w-3xl px-4 py-6 sm:px-6 sm:py-16">
      <div
        className={`flex flex-col gap-6 rounded-2xl border bg-card p-4 text-card-foreground shadow-sm sm:gap-8 sm:p-8 ${fullHeight ? "min-h-[28rem] sm:min-h-[36rem]" : ""}`}
      >
        {children}
      </div>
    </main>
  );
}
