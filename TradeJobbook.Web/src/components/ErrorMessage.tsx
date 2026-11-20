interface ErrorMessageProps {
  message: string | null
}

/** An error box that screen readers announce as soon as it appears. */
export function ErrorMessage({ message }: ErrorMessageProps) {
  if (!message) {
    return null
  }

  return (
    <p className="error-message" role="alert">
      {message}
    </p>
  )
}
