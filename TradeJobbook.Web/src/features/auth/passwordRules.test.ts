import { describe, expect, it } from 'vitest'
import { newPasswordProblems } from './passwordRules.ts'

describe('newPasswordProblems', () => {
  it('accepts a strong, confirmed password that differs from the current one', () => {
    expect(newPasswordProblems('Temp1234abcdEF', 'My-Own-Password-77', 'My-Own-Password-77')).toEqual([])
  })

  it('explains each problem', () => {
    expect(newPasswordProblems('x', 'short', 'short')).toEqual([
      'Use at least 12 characters.',
      'Include an uppercase letter, a lowercase letter and a number.',
    ])
    expect(newPasswordProblems('Same-Password-1', 'Same-Password-1', 'Same-Password-1')).toEqual([
      'Choose a password different from your current one.',
    ])
    expect(newPasswordProblems('Temp1234abcdEF', 'My-Own-Password-77', 'My-Own-Password-78')).toEqual(['The new passwords don’t match.'])
  })
})
