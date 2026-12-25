import { Route, Routes } from "react-router";

import Detail from "./routes/Detail";
import ExpenseForm from "./routes/ExpenseForm";
import Forecast from "./routes/Forecast";
import Import from "./routes/Import";
import Snapshot from "./routes/Snapshot";
import Summary from "./routes/Summary";
import Welcome from "./routes/Welcome";

export default function App() {
  return (
    <Routes>
      <Route path="/" element={<Summary />} />
      <Route path="/welcome" element={<Welcome />} />
      <Route path="/expenses/new" element={<ExpenseForm />} />
      <Route path="/expenses/:id" element={<Detail />} />
      <Route path="/expenses/:id/edit" element={<ExpenseForm />} />
      <Route path="/forecast" element={<Forecast />} />
      <Route path="/import" element={<Import />} />
      <Route path="/snapshot" element={<Snapshot />} />
    </Routes>
  );
}
