namespace Krikbuzz.Api.Services;

public sealed record DemoTeamRoster(string Name, IReadOnlyList<string> Players);

public sealed record DemoFixture(DemoTeamRoster Home, DemoTeamRoster Away);

public static class DemoFixtureSchedule
{
    private static readonly DemoTeamRoster[] Teams =
    [
        new("India", ["Arjun Mehta", "Rohan Verma", "Ishaan Kapoor", "Dev Patel", "Kunal Rao", "Nikhil Shah", "Aarav Joshi", "Kabir Singh", "Aditya Nair", "Vikram Das", "Sameer Khan"]),
        new("Australia", ["Ethan Clarke", "Noah Wilson", "Liam Cooper", "Oliver Hayes", "Jack Turner", "Mason Brooks", "Charlie Reed", "Henry Cole", "Leo Foster", "Max Bennett", "Lucas Ward"]),
        new("England", ["Oliver Grant", "Harry Collins", "Freddie Morgan", "Archie Hughes", "George Foster", "Alfie Bennett", "Charlie Wallace", "Elliot Brooks", "Theo Mason", "Finley Carter", "Jude Powell"]),
        new("South Africa", ["Thabo Mokoena", "Lwazi Ndlovu", "Sibusiso Dlamini", "Kagiso Maseko", "Bongani Zulu", "Sipho Khumalo", "Liam Pretorius", "Ruan Botha", "Dylan Jacobs", "Aiden Coetzee", "Mikael Naidoo"]),
        new("Pakistan", ["Aamir Shah", "Faris Ahmed", "Hassan Malik", "Zain Qureshi", "Usman Tariq", "Bilal Raza", "Saad Hussain", "Danish Iqbal", "Hamza Javed", "Rehan Ali", "Imran Yousaf"]),
        new("New Zealand", ["Lachlan Reid", "Finn Campbell", "Tane Mitchell", "Wiremu King", "Riley Thompson", "Arlo Fraser", "Kauri Wilson", "Matiu Clarke", "Jamie Stewart", "Nico Bennett", "Toby Sinclair"]),
        new("Sri Lanka", ["Kasun Perera", "Nuwan Silva", "Dilan Fernando", "Amal Jayasuriya", "Ravindu Gunasekara", "Chamika Bandara", "Sahan Wickramasinghe", "Isuru Madushan", "Thilina Senanayake", "Charith Ekanayake", "Dinuka Herath"]),
        new("West Indies", ["Jabari Clarke", "Kemar Baptiste", "Akeem Joseph", "Dario Williams", "Malik Thomas", "Javon Richards", "Andre Fraser", "Keshawn Lewis", "Rohan McKenzie", "Tariq Holder", "Zion Campbell"])
    ];

    private static readonly DemoFixture[] Fixtures =
    [
        new(Teams[0], Teams[1]),
        new(Teams[2], Teams[3]),
        new(Teams[4], Teams[5]),
        new(Teams[6], Teams[7])
    ];

    public static DemoFixture ForInnings(int innings)
    {
        if (innings < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(innings));
        }

        var fixtureIndex = ((innings - 1) / 2) % Fixtures.Length;
        return Fixtures[fixtureIndex];
    }

    public static IReadOnlyList<string> BattingLineupForInnings(int innings)
    {
        var fixture = ForInnings(innings);
        return innings % 2 == 1 ? fixture.Home.Players : fixture.Away.Players;
    }

    public static string BowlerForOver(int innings, int over)
    {
        var fixture = ForInnings(innings);
        var bowlingTeam = innings % 2 == 1 ? fixture.Away : fixture.Home;
        return bowlingTeam.Players[T20BowlingRules.BowlerIndexForOver(over)];
    }
}
