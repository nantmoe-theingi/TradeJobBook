using System.Text;

namespace TradeJobbook.Api.Commands;

/// <summary>Reads a password without showing it. Separate from the command so tests can supply passwords.</summary>
public interface IPasswordPrompt
{
    string ReadPassword(string prompt);
}

/// <summary>Reads from the terminal without echoing the characters typed.</summary>
public sealed class ConsolePasswordPrompt : IPasswordPrompt
{
    public string ReadPassword(string prompt)
    {
        Console.Write(prompt);

        // When input is piped (e.g. from a script), there is no terminal to hide characters on.
        if (Console.IsInputRedirected)
        {
            var line = Console.ReadLine() ?? string.Empty;
            Console.WriteLine();
            return line;
        }

        var password = new StringBuilder();

        while (true)
        {
            var key = Console.ReadKey(intercept: true);

            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return password.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (password.Length > 0)
                {
                    password.Length--;
                }
            }
            else if (!char.IsControl(key.KeyChar))
            {
                password.Append(key.KeyChar);
            }
        }
    }
}
