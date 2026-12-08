export function getApiErrorMessage(error: any, fallback = "Thao tác thất bại!") {
  const data = error?.response?.data;

  if (typeof data === "string" && data.trim()) {
    return data.trim();
  }

  if (typeof data?.message === "string" && data.message.trim()) {
    return data.message.trim();
  }

  if (data?.errors && typeof data.errors === "object") {
    const validationMessages = Object.values(data.errors)
      .flatMap((value) => (Array.isArray(value) ? value : [value]))
      .filter((value): value is string => typeof value === "string" && value.trim().length > 0);

    if (validationMessages.length > 0) {
      return validationMessages.join(" ");
    }
  }

  if (!error?.response && typeof error?.message === "string" && error.message.trim()) {
    return error.message.trim();
  }

  return fallback;
}
