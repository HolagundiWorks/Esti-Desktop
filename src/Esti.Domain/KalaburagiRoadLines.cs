namespace Esti.Domain;

public sealed record KalaburagiRoadLine(string Stretch, decimal FromCentre);

public static class KalaburagiRoadLines
{
    public static IReadOnlyList<KalaburagiRoadLine> DraftTable17 { get; } = Array.AsReadOnly<KalaburagiRoadLine>(
    [
        new("Bangalore–Humnabad · Conurbation boundary to Ram Mandir Circle", 18),
        new("Bangalore–Humnabad · Ram Mandir Circle to Venkatgiri Hotel", 25.5m),
        new("Bangalore–Humnabad · Venkatgiri Hotel to Overbridge", 18),
        new("Bangalore–Humnabad · Overbridge to Godutai Nagar Swagat Kaman", 25.5m),
        new("Bangalore–Humnabad · Godutai Nagar Swagat Kaman to Jewargi Cross", 18),
        new("Bangalore–Humnabad · Jewargi Cross to Sardar Vallabhbhai Patel Circle", 18),
        new("Bangalore–Humnabad · Sardar Vallabhbhai Patel Circle to Jagat Circle", 18),
        new("Bangalore–Humnabad · Jagat Circle to Humnabad Base", 15),
        new("Sedam Road · Bangalore–Humnabad Road to conurbation limits", 18),
        new("S.B. Temple Road · Sardar Vallabhbhai Patel Circle to Aland Circle", 15),
        new("M.S.K. Mill Road · Jewargi Cross to M.S.K. Mill", 18),
        new("M.S.K. Mill Road · M.S.K. Mill to Ring Road", 18),
        new("M.S.K. Mill Road · Ring Road to Government Warehouse, Heerapur", 11.5m),
        new("M.S.K. Mill Road · Government Warehouse to conurbation limits", 15),
        new("Old Jewargi Road · Ram Mandir to Mohan Lodge", 18),
        new("Aland Road · Aland Circle to conurbation limits", 18),
        new("Sulthanpur Road · Gunj Junction to Filterbed", 15),
        new("Sulthanpur Road · Filterbed to conurbation limits", 15),
        new("Sulthanpur Road · Filterbed to Sulthanpur", 15),
        new("Sulthanpur Road · Filterbed to Ring Road", 15),
        new("Darga Road · Jagat Circle to Humnabad Road", 11.5m),
        new("Basaveshwar Nagar Road · Sangtraswadi Cross to Ring Road", 11.5m),
        new("Azadapur Road · Darga Road to Azadapur", 11.5m),
        new("Bazar Road · Prakash Theater to National Chowk via Ganesh Mandir", 7.5m),
        new("Bazar Road · Tirandaza Talkies to Saraf Bazar Circle via Chappal Bazaar", 9),
        new("Shahabazar Road · Aland Road Circle to Ring Road via Lal Hanuman Temple", 9),
        new("Junge Brothers Road · Lalgiri Circle to Ring Road", 11.5m),
        new("Shahabad Road · RTO Circle to conurbation limits via Rajapur", 18),
        new("Kusnoor Road · Ambedkar Hostel to Kusnoor Village", 11.5m),
        new("Kusnoor Road · Kusnoor Village to Outer Ring Road", 15),
        new("S.B. College Road · S.B. Temple Road to Jewargi Cross", 11.5m),
        new("Tank Bund Road · Jagat Circle to Goa Hotel", 11.5m),
        new("PDA Engineering College Road · S.V.P. Circle to PDA Engineering College", 9),
        new("PDA Engineering College Road · PDA Engineering College to Railway Station", 9),
        new("Station Road · Railway Station to S.V.P. Circle", 11.5m),
        new("Hagaraga Road · National Chowk to Ring Road via KBN Darga", 11.5m),
        new("Hagaraga Road · Ring Road to conurbation limits", 18),
        new("KBN College Road · Hagaraga Road to Ring Road", 9),
        new("Udanoor Road · Jewargi Road to conurbation limits", 11.5m),
        new("Kesartagi Road · PDA Engineering College to conurbation limits", 18),
        new("Jeelanabad Road · M.S.K. Mill to Ring Road", 11.5m),
        new("Rajapur Road · Government Polytechnic to Shahabad Road", 11.5m),
        new("Saw Mill Road · Prakash Theater to Aland Circle", 11.5m)
    ]);

    public static decimal FromBoundary(KalaburagiRoadLine line, decimal surveyedOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(surveyedOffset);
        return Math.Max(0, line.FromCentre - surveyedOffset);
    }
}
