import { Link, NavLink } from "react-router";

import styles from "./Header.module.css";

// Dashboard.es.md § 4.1, adapted per spec 12.3: only Resumen and Previsión — no
// "Suscripciones"/"Categorías", those screens don't exist in this app.
export default function Header() {
  return (
    <header className={styles.header}>
      <Link to="/" className={styles.logo}>
        Subscription Manager
      </Link>
      <nav className={styles.nav}>
        <NavLink
          to="/"
          end
          className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}
        >
          Resumen
        </NavLink>
        <NavLink
          to="/forecast"
          className={({ isActive }) => (isActive ? styles.navLinkActive : styles.navLink)}
        >
          Previsión
        </NavLink>
        <Link to="/expenses/new" className={styles.newExpenseButton}>
          Nuevo gasto
        </Link>
      </nav>
    </header>
  );
}
