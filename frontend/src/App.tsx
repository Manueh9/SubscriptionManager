// SPDX-License-Identifier: AGPL-3.0-or-later
// Copyright (C) 2026 Manuel Garcia Rodriguez

import { Route, Routes } from "react-router";

import Detail from "./routes/Detail";
import ExpenseForm from "./routes/ExpenseForm";
import Forecast from "./routes/Forecast";
import Home from "./routes/Home";
import Import from "./routes/Import";
import Snapshot from "./routes/Snapshot";

export default function App() {
  return (
    <Routes>
      <Route path="/" element={<Home />} />
      <Route path="/expenses/new" element={<ExpenseForm />} />
      <Route path="/expenses/:id" element={<Detail />} />
      <Route path="/expenses/:id/edit" element={<ExpenseForm />} />
      <Route path="/forecast" element={<Forecast />} />
      <Route path="/import" element={<Import />} />
      <Route path="/snapshot" element={<Snapshot />} />
    </Routes>
  );
}
