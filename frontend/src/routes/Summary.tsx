import { useEffect, useState } from "react";

import { getExpenses, getSummary } from "../api";
import type { RecurringExpense, Summary as SummaryData } from "../api/types";
import Header from "../components/Header";
import PeriodToggle, { type Period } from "../components/PeriodToggle";
import styles from "./Summary.module.css";
import CategorySunburst from "./summary/CategorySunburst";
import SummaryStats from "./summary/SummaryStats";
import TotalAmount from "./summary/TotalAmount";
import UpcomingEventsList from "./summary/UpcomingEventsList";
import Wallet from "./summary/Wallet";

export default function Summary() {
  const [period, setPeriod] = useState<Period>("month");
  const [summary, setSummary] = useState<SummaryData | null>(null);
  const [expenses, setExpenses] = useState<RecurringExpense[] | null>(null);

  useEffect(() => {
    let cancelled = false;
    getSummary().then((data) => {
      if (!cancelled) setSummary(data);
    });
    getExpenses("active").then((data) => {
      if (!cancelled) setExpenses(data);
    });
    return () => {
      cancelled = true;
    };
  }, []);

  return (
    <div className={styles.page}>
      <Header />
      <main className={styles.content}>
        <section className={styles.left}>
          <PeriodToggle value={period} onChange={setPeriod} />
          {summary && (
            <>
              <TotalAmount
                amount={period === "month" ? summary.monthlyTotal : summary.annualTotal}
                period={period}
              />
              <SummaryStats
                activeCount={summary.activeCount}
                next30DaysTotal={summary.next30Days.total}
                monthlyToSetAside={summary.monthlyToSetAside}
              />
              <UpcomingEventsList events={summary.upcomingEvents} />
              <CategorySunburst
                byKind={summary.byKind}
                period={period}
                total={period === "month" ? summary.monthlyTotal : summary.annualTotal}
              />
            </>
          )}
        </section>
        <section className={styles.right}>
          {/* Incomplete expenses have no real cycle data (nextChargeDate/cycleProgress are
              null) — spec 12.2 gives them their own banner ("Tienes 2 gastos sin completar"),
              not a card here; that banner is mini-fase I, not drawn yet. */}
          {expenses && <Wallet expenses={expenses.filter((expense) => !expense.isIncomplete)} period={period} />}
        </section>
      </main>
    </div>
  );
}
