using System;
using System.Collections.Generic;
using System.IO;

namespace XTyping
{
    // English words that Telex would otherwise rewrite. F9 gives the Vietnamese
    // reading, and the personal dictionary overrides this list.
    internal sealed partial class Bilingual
    {
        // Kept whatever the Vietnamese reading is: computer terms, names of products,
        // and words whose Vietnamese twin (rết, tét, ứa) is far less common.
        static readonly HashSet<string> Chosen = Telex.Words(@"
            reset resets test tests testing tester text next user users username
            server servers service services system systems windows window word words
            software hardware driver drivers folder folders file files profile profiles
            browser password passwords offline online website websites web wifi
            network networks download downloads upload uploads update updates
            upgrade setup startup backup restore restart release releases version
            versions install installer setting settings search share screen
            keyboard mouse monitor printer camera message messages messenger
            account accounts address press express access process success
            class classes pass passed office offer off staff coffee
            support report reports export import imports review reviews preview
            view views new news few show shows showroom slow flow follow
            power powerpoint tower answer answers workflow
            data database state status start starts smart chart
            design designs desktop laptop template templates temp
            case cases base phase phrase care square
            core score store stores more sale sales save saved same safe cause pause
            use used uses close closed choose loose
            where were was war
            worker workers work works world order orders border
            error errors mirror sorry carry marry sort short sport sports port
            form forms format forward from after offset effect effective default defaults
            first owner lower allow below yellow
            fix fixed fixes expert extra
            project projects object objects subject
            feedback full fill free fresh friday
            source resource resources course courses
            manager managers customer customers number numbers member members
            paper layer player players prefer
            sheet sheets drive drives
            google facebook youtube zoom github gitlab outlook macbook airdrop dropbox
            autocad revit excel onedrive sharepoint wordpress photoshop chrome firefox
            android playstore appstore netflix shopee lazada tiktok instagram messenger
            www dvd usb iso aws ios css https rss sms gps cpu ups isp ips pos sys sims phys pix ex mins vips reps
            days term town down cost charm chest corn horn born burn turn trust trans virus visa usa asian photos
            best most must boost chips quest guest queens adam mary gary refer honor norm parts taxi sofa hero
            mono nasa casa iran arab host hosts const corp var
            mafia apps xmas diff asians cafe cafes asus asin espn exp bios meters metres kids rolex casio boston
            howto homepage hometown chinatown karma paris rosa morse beethoven
            doesn wasn isn hasn aren weren wouldn couldn shouldn didn hadn haven ain mustn needn");

        // From src/english.txt: words that Telex changes into something Vietnamese
        // does not use, and (Shared) words it changes into real Vietnamese ones.
        internal static readonly HashSet<string> Foreign = new HashSet<string>(Chosen, StringComparer.OrdinalIgnoreCase);
        internal static readonly HashSet<string> Shared = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        static Bilingual()
        {
            using (var stream = typeof(Bilingual).Assembly.GetManifestResourceStream("XTyping.english.txt"))
            using (var reader = new StreamReader(stream))
                for (string line; (line = reader.ReadLine()) != null; )
                {
                    if (line.Length == 0 || line[0] == '#') continue;
                    if (line[0] == '=') Shared.Add(line.Substring(1));
                    else Foreign.Add(line);
                }
        }
    }
}
