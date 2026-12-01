import { RegisterForm } from "@/features/auth/register/ui/RegisterForm";

// Page отвечает за маршрут /register и собирает feature-компонент страницы.
// Логика формы находится внутри feature/auth/register.
export default function RegisterPage() {
  return <RegisterForm />;
}
