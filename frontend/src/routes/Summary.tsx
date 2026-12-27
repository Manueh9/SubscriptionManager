// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { useEffect, useState } from "react";

import { getExpenses, getSummary } from "../api";
import type { RecurringExpense, Summary as SummaryData } from "../api/types";
import Header from "../components/Header";
import PeriodToggle, { type Period } from "../components/PeriodToggle";
import styles from "./Summary.module.css";
import CategorySunburst from "./summary/CategorySunburst";
import IncompleteNotice from "./summary/IncompleteNotice";
import PausedAndCancelledSection from "./summary/PausedAndCancelledSection";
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
    // "all", not "active": the paused/cancelled section (spec 12.2) needs those too, and an
    // incomplete expense can in principle carry any status.
    getExpenses("all").then((data) => {
      if (!cancelled) setExpenses(data);
    });
    return () => {
      cancelled = true;
    };
  }, []);

  const incompleteExpenses = expenses?.filter((expense) => expense.isIncomplete) ?? [];
  const inactiveExpenses = expenses?.filter((expense) => expense.status !== "Active") ?? [];
  // Cards in Wallet show real cycle data (nextChargeDate/cycleProgress) — incomplete expenses
  // have none of that, and get their own banner above instead (spec 12.2).
  const activeExpenses = expenses?.filter((expense) => expense.status === "Active" && !expense.isIncomplete);

  return (
    <div className={styles.page}>
      <Header />
      <IncompleteNotice expenses={incompleteExpenses} />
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
          {activeExpenses && <Wallet expenses={activeExpenses} period={period} />}
        </section>
      </main>
      <PausedAndCancelledSection expenses={inactiveExpenses} />
    </div>
  );
}
