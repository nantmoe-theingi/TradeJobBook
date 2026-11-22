/** The API's password policy (TradeJobbook.Infrastructure DependencyInjection): checked here only to help the user. */
export const PASSWORD_MIN_LENGTH = 12

/** Problems with a new password that can be spotted before sending it; the API checks the same rules. */
export function newPasswordProblems(current: string, next: string, confirmation: string): string[] {
  const problems: string[] = []
  if (next.length < PASSWORD_MIN_LENGTH) problems.push(`Use at least ${PASSWORD_MIN_LENGTH} characters.`)
  if (!/[a-z]/.test(next) || !/[A-Z]/.test(next) || !/[0-9]/.test(next)) {
    problems.push('Include an uppercase letter, a lowercase letter and a number.')
  }
  if (next !== '' && next === current) problems.push('Choose a password different from your current one.')
  if (confirmation !== next) problems.push('The new passwords don’t match.')
  return problems
}
