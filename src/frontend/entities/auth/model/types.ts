// Ответ backend после успешной регистрации.
// Этот тип описывает форму данных, которую frontend ожидает получить
// от endpoint POST /auth/register.
export type RegisterResponse = {
  userId: string;
};

export type CurrentUser = {
  id: string;
  email: string;
  roles: string[];
};

export type AuthMode = "jwt" | "cookie";
