using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MSG.BlazorApp.Contracts.Permissions;
using MSG.BlazorApp.Domain.Entities;
using Org.BouncyCastle.Bcpg.Sig;
using System.Data;

namespace MSG.BlazorApp.Infrastructure.Persistence;

public class SeedDataService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<ApplicationRole> _roleManager;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _env;
    private readonly ILogger<SeedDataService> _logger;
    private readonly AppDbContext _db;

    // The literal defaults documented in appsettings.json/README -- public knowledge once
    // this repo is public. Seeding them outside Development would hand out a known admin
    // login on any deployment where the operator forgot to override Seed:*Password.
    private const string DefaultAdminPassword = "Admin@123456";
    private const string DefaultManagerPassword = "Manager@123456";
    private const string DefaultGenericUserPassword = "User@123456";

    private static readonly string[] Roles = ["Admin", "Manager", "User"];

    // Default permissions per non-Admin role: (view, add, edit, delete)
    private static readonly Dictionary<string, (bool view, bool add, bool edit, bool delete)> DefaultPermissions = new()
    {
        ["Manager"] = (true, true, true, false),
        ["User"]    = (true, false, false, false),
    };

    private static readonly Dictionary<string, (string isoCode, string Name)> Currencies = new() {
        ["ARS"] = ("ARS", "Peso Argentino"),
        ["USD"] = ("USD", "US Dollar"),
        ["EUR"] = ("EUR", "Euro")
    };

    private static readonly Dictionary<string, (string Name, bool IsEnabled)> Languages = new()
    {
        ["es"]    = ("Español", true),
        ["en"]    = ("English", true),
        ["pt"]    = ("Portugues", false),
        ["it"]    = ("Italiano", false),
        ["fr"]    = ("Frances", false),
        ["es-mx"] = ("Español MX", false)
    };

    public SeedDataService(
        UserManager<ApplicationUser> userManager,
        RoleManager<ApplicationRole> roleManager,
        IConfiguration configuration,
        IHostEnvironment env,
        ILogger<SeedDataService> logger,
        AppDbContext db)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _configuration = configuration;
        _env = env;
        _logger = logger;
        _db = db;
    }

    private bool RefusesPlaceholderPassword(string accountLabel, string configKey, string password, string knownDefault)
    {
        if (_env.IsDevelopment() || password != knownDefault) return false;

        _logger.LogError(
            "Refusing to seed the default {Account} account with its well-known placeholder password outside Development. " +
            "Set {ConfigKey} via environment variables or a secret manager before deploying.", accountLabel, configKey);
        return true;
    }

    public async Task SeedAsync()
    {
        _db.AuditingEnabled = false;
        try
        {
            await SeedRolesAsync();
            await SeedAdminUserAsync();
            await SeedManagerUserAsync();
            await SeedUserAsync();
            await SeedDefaultPermissionsAsync();
            await SeedCurrenciesAsync();
            await SeedLanguagesAsync();
            await SeedCountriesAsync();
            await SeedProvincesAsync();
            await SeedCitiesAsync();
        }
        finally
        {
            _db.AuditingEnabled = true;
        }
    }

    private async Task SeedRolesAsync()
    {
        foreach (var roleName in Roles)
        {
            if (!await _roleManager.RoleExistsAsync(roleName))
            {
                var result = await _roleManager.CreateAsync(new ApplicationRole(roleName));
                if (!result.Succeeded)
                    _logger.LogError("Failed to create role {Role}: {Errors}", roleName,
                        string.Join(", ", result.Errors.Select(e => e.Description)));
            }
        }
    }

    private async Task SeedAdminUserAsync()
    {
        var email = _configuration["Seed:AdminEmail"] ?? "admin@msgapp.com";
        var password = _configuration["Seed:AdminPassword"] ?? DefaultAdminPassword;

        if (RefusesPlaceholderPassword("Admin", "Seed:AdminPassword", password, DefaultAdminPassword))
            return;

        if (await _userManager.FindByEmailAsync(email) is not null)
            return;

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = "System",
            LastName = "Admin",
            EmailConfirmed = true,
            IsActive = true
        };

        var result = await _userManager.CreateAsync(user, password);
        if (result.Succeeded)
        {
            await _userManager.AddToRoleAsync(user, "Admin");
        }
        else
        {
            _logger.LogError("Failed to seed admin user: {Errors}",
                string.Join(", ", result.Errors.Select(e => e.Description)));
        }
    }

    private async Task SeedManagerUserAsync()
    {
        var email = _configuration["Seed:ManagerEmail"] ?? "manager@msgapp.com";
        var password = _configuration["Seed:ManagerPassword"] ?? DefaultManagerPassword;

        if (RefusesPlaceholderPassword("Manager", "Seed:ManagerPassword", password, DefaultManagerPassword))
            return;

        if (await _userManager.FindByEmailAsync(email) is not null)
            return;

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = "Manager",
            LastName = "Manager",
            EmailConfirmed = true,
            IsActive = true
        };

        var result = await _userManager.CreateAsync(user, password);
        if (result.Succeeded)
        {
            await _userManager.AddToRoleAsync(user, "Manager");
        }
        else
        {
            _logger.LogError("Failed to seed manager user: {Errors}",
                string.Join(", ", result.Errors.Select(e => e.Description)));
        }
    }

    private async Task SeedUserAsync()
    {
        var email = _configuration["Seed:GenericUserEmail"] ?? "user@msgapp.com";
        var password = _configuration["Seed:GenericUserPassword"] ?? DefaultGenericUserPassword;

        if (RefusesPlaceholderPassword("Generic User", "Seed:GenericUserPassword", password, DefaultGenericUserPassword))
            return;

        if (await _userManager.FindByEmailAsync(email) is not null)
            return;

        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = "Generic",
            LastName = "User",
            EmailConfirmed = true,
            IsActive = true
        };

        var result = await _userManager.CreateAsync(user, password);
        if (result.Succeeded)
        {
            await _userManager.AddToRoleAsync(user, "User");
        }
        else
        {
            _logger.LogError("Failed to seed generic user: {Errors}",
                string.Join(", ", result.Errors.Select(e => e.Description)));
        }
    }

    private async Task SeedDefaultPermissionsAsync()
    {
        foreach (var (roleName, defaults) in DefaultPermissions)
        {
            var role = await _roleManager.FindByNameAsync(roleName);
            if (role is null) continue;

            foreach (var feature in AppFeatures.All)
            {
                var exists = await _db.FeaturePermissions
                    .AnyAsync(fp => fp.RoleId == role.Id && fp.Feature == feature);

                if (exists) continue;

                _db.FeaturePermissions.Add(new FeaturePermission
                {
                    RoleId = role.Id,
                    Feature = feature,
                    CanView   = defaults.view,
                    CanAdd    = defaults.add,
                    CanEdit   = defaults.edit,
                    CanDelete = defaults.delete
                });
            }
        }

        await _db.SaveChangesAsync();
    }

    private async Task SeedCurrenciesAsync()
    {
        foreach (var (isoCode, data) in Currencies)
        {
            var exists = await _db.Currencies
                    .AnyAsync(c => c.ISO == isoCode);

            if (exists) continue;

            _db.Currencies.Add(new Currency
            {
                ISO = isoCode,
                Name = data.Name
            });
        }

        await _db.SaveChangesAsync();
    }

    private async Task SeedLanguagesAsync()
    {
        foreach (var (code, data) in Languages)
        {
            var exists = await _db.Languages.AnyAsync(l => l.Code == code);
            if (exists) continue;

            _db.Languages.Add(new Language
            {
                Code = code,
                Name = data.Name,
                IsEnabled = data.IsEnabled
            });
        }

        await _db.SaveChangesAsync();
    }

    private async Task SeedCountriesAsync()
    {
        foreach (var (iso2, data) in Countries)
        {
            var exists = await _db.Countries.AnyAsync(c => c.ISO2 == iso2);
            if (exists) continue;

            _db.Countries.Add(new Country
            {
                Name = data.name,
                ISO2 = iso2,
                ISO3 = data.iso3,
                ISONumeric = data.numeric,
                PhonePrefix = data.phone
            });
        }

        await _db.SaveChangesAsync();
    }

    private async Task SeedProvincesAsync()
    {
        var argentina = await _db.Countries.FirstOrDefaultAsync(c => c.ISO2 == "AR");
        if (argentina is null) return;

        foreach (var (name, cities) in ArgentinaProvinces)
        {
            var exists = await _db.Provinces.AnyAsync(p => p.Name == name && p.CountryId == argentina.Id);
            if (exists) continue;

            var province = new Province { Name = name, CountryId = argentina.Id };
            _db.Provinces.Add(province);
            await _db.SaveChangesAsync();
        }
    }

    private async Task SeedCitiesAsync()
    {
        var argentina = await _db.Countries.FirstOrDefaultAsync(c => c.ISO2 == "AR");
        if (argentina is null) return;

        var provinces = await _db.Provinces.Where(p => p.CountryId == argentina.Id).ToListAsync();
        var provinceDict = provinces.ToDictionary(p => p.Name);

        foreach (var (provinceName, cities) in ArgentinaProvinces)
        {
            if (!provinceDict.TryGetValue(provinceName, out var province)) continue;

            foreach (var city in cities)
            {
                var exists = await _db.Cities.AnyAsync(c => c.Name == city.name && c.ProvinceId == province.Id);
                if (exists) continue;

                _db.Cities.Add(new City
                {
                    Name = city.name,
                    ProvinceId = province.Id,
                    Latitude = city.lat,
                    Longitude = city.lng,
                    PostalCodePattern = city.postalCode
                });
            }
        }

        await _db.SaveChangesAsync();
    }

    private static readonly Dictionary<string, (string name, string iso3, string numeric, string? phone)> Countries = new()
    {
        ["AD"] = ("Andorra", "AND", "020", "+376"),
        ["AE"] = ("United Arab Emirates", "ARE", "784", "+971"),
        ["AF"] = ("Afghanistan", "AFG", "004", "+93"),
        ["AG"] = ("Antigua and Barbuda", "ATG", "028", "+1-268"),
        ["AL"] = ("Albania", "ALB", "008", "+355"),
        ["AM"] = ("Armenia", "ARM", "051", "+374"),
        ["AO"] = ("Angola", "AGO", "024", "+244"),
        ["AR"] = ("Argentina", "ARG", "032", "+54"),
        ["AT"] = ("Austria", "AUT", "040", "+43"),
        ["AU"] = ("Australia", "AUS", "036", "+61"),
        ["AZ"] = ("Azerbaijan", "AZE", "031", "+994"),
        ["BA"] = ("Bosnia and Herzegovina", "BIH", "070", "+387"),
        ["BB"] = ("Barbados", "BRB", "052", "+1-246"),
        ["BD"] = ("Bangladesh", "BGD", "050", "+880"),
        ["BE"] = ("Belgium", "BEL", "056", "+32"),
        ["BF"] = ("Burkina Faso", "BFA", "854", "+226"),
        ["BG"] = ("Bulgaria", "BGR", "100", "+359"),
        ["BH"] = ("Bahrain", "BHR", "048", "+973"),
        ["BI"] = ("Burundi", "BDI", "108", "+257"),
        ["BJ"] = ("Benin", "BEN", "204", "+229"),
        ["BN"] = ("Brunei", "BRN", "096", "+673"),
        ["BO"] = ("Bolivia", "BOL", "068", "+591"),
        ["BR"] = ("Brazil", "BRA", "076", "+55"),
        ["BS"] = ("Bahamas", "BHS", "044", "+1-242"),
        ["BT"] = ("Bhutan", "BTN", "064", "+975"),
        ["BW"] = ("Botswana", "BWA", "072", "+267"),
        ["BY"] = ("Belarus", "BLR", "112", "+375"),
        ["BZ"] = ("Belize", "BLZ", "084", "+501"),
        ["CA"] = ("Canada", "CAN", "124", "+1"),
        ["CD"] = ("DR Congo", "COD", "180", "+243"),
        ["CF"] = ("Central African Republic", "CAF", "140", "+236"),
        ["CG"] = ("Congo", "COG", "178", "+242"),
        ["CH"] = ("Switzerland", "CHE", "756", "+41"),
        ["CI"] = ("Ivory Coast", "CIV", "384", "+225"),
        ["CL"] = ("Chile", "CHL", "152", "+56"),
        ["CM"] = ("Cameroon", "CMR", "120", "+237"),
        ["CN"] = ("China", "CHN", "156", "+86"),
        ["CO"] = ("Colombia", "COL", "170", "+57"),
        ["CR"] = ("Costa Rica", "CRI", "188", "+506"),
        ["CU"] = ("Cuba", "CUB", "192", "+53"),
        ["CV"] = ("Cape Verde", "CPV", "132", "+238"),
        ["CY"] = ("Cyprus", "CYP", "196", "+357"),
        ["CZ"] = ("Czech Republic", "CZE", "203", "+420"),
        ["DE"] = ("Germany", "DEU", "276", "+49"),
        ["DJ"] = ("Djibouti", "DJI", "262", "+253"),
        ["DK"] = ("Denmark", "DNK", "208", "+45"),
        ["DO"] = ("Dominican Republic", "DOM", "214", "+1-809"),
        ["DZ"] = ("Algeria", "DZA", "012", "+213"),
        ["EC"] = ("Ecuador", "ECU", "218", "+593"),
        ["EE"] = ("Estonia", "EST", "233", "+372"),
        ["EG"] = ("Egypt", "EGY", "818", "+20"),
        ["ER"] = ("Eritrea", "ERI", "232", "+291"),
        ["ES"] = ("Spain", "ESP", "724", "+34"),
        ["ET"] = ("Ethiopia", "ETH", "231", "+251"),
        ["FI"] = ("Finland", "FIN", "246", "+358"),
        ["FJ"] = ("Fiji", "FJI", "242", "+679"),
        ["FM"] = ("Micronesia", "FSM", "583", "+691"),
        ["FR"] = ("France", "FRA", "250", "+33"),
        ["GA"] = ("Gabon", "GAB", "266", "+241"),
        ["GB"] = ("United Kingdom", "GBR", "826", "+44"),
        ["GD"] = ("Grenada", "GRD", "308", "+1-473"),
        ["GE"] = ("Georgia", "GEO", "268", "+995"),
        ["GH"] = ("Ghana", "GHA", "288", "+233"),
        ["GM"] = ("Gambia", "GMB", "270", "+220"),
        ["GN"] = ("Guinea", "GIN", "324", "+224"),
        ["GQ"] = ("Equatorial Guinea", "GNQ", "226", "+240"),
        ["GR"] = ("Greece", "GRC", "300", "+30"),
        ["GT"] = ("Guatemala", "GTM", "320", "+502"),
        ["GW"] = ("Guinea-Bissau", "GNB", "624", "+245"),
        ["GY"] = ("Guyana", "GUY", "328", "+592"),
        ["HN"] = ("Honduras", "HND", "340", "+504"),
        ["HR"] = ("Croatia", "HRV", "191", "+385"),
        ["HT"] = ("Haiti", "HTI", "332", "+509"),
        ["HU"] = ("Hungary", "HUN", "348", "+36"),
        ["ID"] = ("Indonesia", "IDN", "360", "+62"),
        ["IE"] = ("Ireland", "IRL", "372", "+353"),
        ["IL"] = ("Israel", "ISR", "376", "+972"),
        ["IN"] = ("India", "IND", "356", "+91"),
        ["IQ"] = ("Iraq", "IRQ", "368", "+964"),
        ["IR"] = ("Iran", "IRN", "364", "+98"),
        ["IS"] = ("Iceland", "ISL", "352", "+354"),
        ["IT"] = ("Italy", "ITA", "380", "+39"),
        ["JM"] = ("Jamaica", "JAM", "388", "+1-876"),
        ["JO"] = ("Jordan", "JOR", "400", "+962"),
        ["JP"] = ("Japan", "JPN", "392", "+81"),
        ["KE"] = ("Kenya", "KEN", "404", "+254"),
        ["KG"] = ("Kyrgyzstan", "KGZ", "417", "+996"),
        ["KH"] = ("Cambodia", "KHM", "116", "+855"),
        ["KI"] = ("Kiribati", "KIR", "296", "+686"),
        ["KM"] = ("Comoros", "COM", "174", "+269"),
        ["KN"] = ("Saint Kitts and Nevis", "KNA", "659", "+1-869"),
        ["KP"] = ("North Korea", "PRK", "408", "+850"),
        ["KR"] = ("South Korea", "KOR", "410", "+82"),
        ["KW"] = ("Kuwait", "KWT", "414", "+965"),
        ["KZ"] = ("Kazakhstan", "KAZ", "398", "+7"),
        ["LA"] = ("Laos", "LAO", "418", "+856"),
        ["LB"] = ("Lebanon", "LBN", "422", "+961"),
        ["LC"] = ("Saint Lucia", "LCA", "662", "+1-758"),
        ["LI"] = ("Liechtenstein", "LIE", "438", "+423"),
        ["LK"] = ("Sri Lanka", "LKA", "144", "+94"),
        ["LR"] = ("Liberia", "LBR", "430", "+231"),
        ["LS"] = ("Lesotho", "LSO", "426", "+266"),
        ["LT"] = ("Lithuania", "LTU", "440", "+370"),
        ["LU"] = ("Luxembourg", "LUX", "442", "+352"),
        ["LV"] = ("Latvia", "LVA", "428", "+371"),
        ["LY"] = ("Libya", "LBY", "434", "+218"),
        ["MA"] = ("Morocco", "MAR", "504", "+212"),
        ["MC"] = ("Monaco", "MCO", "492", "+377"),
        ["MD"] = ("Moldova", "MDA", "498", "+373"),
        ["ME"] = ("Montenegro", "MNE", "499", "+382"),
        ["MG"] = ("Madagascar", "MDG", "450", "+261"),
        ["MK"] = ("North Macedonia", "MKD", "807", "+389"),
        ["ML"] = ("Mali", "MLI", "466", "+223"),
        ["MM"] = ("Myanmar", "MMR", "104", "+95"),
        ["MN"] = ("Mongolia", "MNG", "496", "+976"),
        ["MR"] = ("Mauritania", "MRT", "478", "+222"),
        ["MT"] = ("Malta", "MLT", "470", "+356"),
        ["MU"] = ("Mauritius", "MUS", "480", "+230"),
        ["MV"] = ("Maldives", "MDV", "462", "+960"),
        ["MW"] = ("Malawi", "MWI", "454", "+265"),
        ["MX"] = ("Mexico", "MEX", "484", "+52"),
        ["MY"] = ("Malaysia", "MYS", "458", "+60"),
        ["MZ"] = ("Mozambique", "MOZ", "508", "+258"),
        ["NA"] = ("Namibia", "NAM", "516", "+264"),
        ["NE"] = ("Niger", "NER", "562", "+227"),
        ["NG"] = ("Nigeria", "NGA", "566", "+234"),
        ["NI"] = ("Nicaragua", "NIC", "558", "+505"),
        ["NL"] = ("Netherlands", "NLD", "528", "+31"),
        ["NO"] = ("Norway", "NOR", "578", "+47"),
        ["NP"] = ("Nepal", "NPL", "524", "+977"),
        ["NR"] = ("Nauru", "NRU", "520", "+674"),
        ["NZ"] = ("New Zealand", "NZL", "554", "+64"),
        ["OM"] = ("Oman", "OMN", "512", "+968"),
        ["PA"] = ("Panama", "PAN", "591", "+507"),
        ["PE"] = ("Peru", "PER", "604", "+51"),
        ["PG"] = ("Papua New Guinea", "PNG", "598", "+675"),
        ["PH"] = ("Philippines", "PHL", "608", "+63"),
        ["PK"] = ("Pakistan", "PAK", "586", "+92"),
        ["PL"] = ("Poland", "POL", "616", "+48"),
        ["PT"] = ("Portugal", "PRT", "620", "+351"),
        ["PY"] = ("Paraguay", "PRY", "600", "+595"),
        ["QA"] = ("Qatar", "QAT", "634", "+974"),
        ["RO"] = ("Romania", "ROU", "642", "+40"),
        ["RS"] = ("Serbia", "SRB", "688", "+381"),
        ["RU"] = ("Russia", "RUS", "643", "+7"),
        ["RW"] = ("Rwanda", "RWA", "646", "+250"),
        ["SA"] = ("Saudi Arabia", "SAU", "682", "+966"),
        ["SB"] = ("Solomon Islands", "SLB", "090", "+677"),
        ["SC"] = ("Seychelles", "SYC", "690", "+248"),
        ["SD"] = ("Sudan", "SDN", "729", "+249"),
        ["SE"] = ("Sweden", "SWE", "752", "+46"),
        ["SG"] = ("Singapore", "SGP", "702", "+65"),
        ["SI"] = ("Slovenia", "SVN", "705", "+386"),
        ["SK"] = ("Slovakia", "SVK", "703", "+421"),
        ["SL"] = ("Sierra Leone", "SLE", "694", "+232"),
        ["SM"] = ("San Marino", "SMR", "674", "+378"),
        ["SN"] = ("Senegal", "SEN", "686", "+221"),
        ["SO"] = ("Somalia", "SOM", "706", "+252"),
        ["SR"] = ("Suriname", "SUR", "740", "+597"),
        ["SS"] = ("South Sudan", "SSD", "728", "+211"),
        ["SV"] = ("El Salvador", "SLV", "222", "+503"),
        ["SY"] = ("Syria", "SYR", "760", "+963"),
        ["SZ"] = ("Eswatini", "SWZ", "748", "+268"),
        ["TD"] = ("Chad", "TCD", "148", "+235"),
        ["TG"] = ("Togo", "TGO", "768", "+228"),
        ["TH"] = ("Thailand", "THA", "764", "+66"),
        ["TJ"] = ("Tajikistan", "TJK", "762", "+992"),
        ["TL"] = ("Timor-Leste", "TLS", "626", "+670"),
        ["TM"] = ("Turkmenistan", "TKM", "795", "+993"),
        ["TN"] = ("Tunisia", "TUN", "788", "+216"),
        ["TO"] = ("Tonga", "TON", "776", "+676"),
        ["TR"] = ("Turkey", "TUR", "792", "+90"),
        ["TT"] = ("Trinidad and Tobago", "TTO", "780", "+1-868"),
        ["TV"] = ("Tuvalu", "TUV", "798", "+688"),
        ["TW"] = ("Taiwan", "TWN", "158", "+886"),
        ["TZ"] = ("Tanzania", "TZA", "834", "+255"),
        ["UA"] = ("Ukraine", "UKR", "804", "+380"),
        ["UG"] = ("Uganda", "UGA", "800", "+256"),
        ["US"] = ("United States", "USA", "840", "+1"),
        ["UY"] = ("Uruguay", "URY", "858", "+598"),
        ["UZ"] = ("Uzbekistan", "UZB", "860", "+998"),
        ["VA"] = ("Vatican City", "VAT", "336", "+379"),
        ["VE"] = ("Venezuela", "VEN", "862", "+58"),
        ["VN"] = ("Vietnam", "VNM", "704", "+84"),
        ["VU"] = ("Vanuatu", "VUT", "548", "+678"),
        ["WS"] = ("Samoa", "WSM", "882", "+685"),
        ["XK"] = ("Kosovo", "XKX", "0", "+383"),
        ["YE"] = ("Yemen", "YEM", "887", "+967"),
        ["ZA"] = ("South Africa", "ZAF", "710", "+27"),
        ["ZM"] = ("Zambia", "ZMB", "894", "+260"),
        ["ZW"] = ("Zimbabwe", "ZWE", "716", "+263"),
    };

    private static readonly Dictionary<string, List<(string name, decimal? lat, decimal? lng, string? postalCode)>> ArgentinaProvinces = new()
    {
        ["Buenos Aires"] = [
            ("La Plata", -34.92m, -57.95m, "B1900"),
            ("Mar del Plata", -38.00m, -57.56m, "B7600"),
            ("Bahía Blanca", -38.72m, -62.27m, "B8000"),
            ("Tandil", -37.32m, -59.13m, "B7000"),
            ("Olavarría", -36.89m, -60.32m, "B7400")
        ],
        ["Catamarca"] = [
            ("San Fernando del Valle de Catamarca", -28.47m, -65.78m, "K4700")
        ],
        ["Chaco"] = [
            ("Resistencia", -27.46m, -59.04m, "H3500")
        ],
        ["Chubut"] = [
            ("Rawson", -43.30m, -65.10m, "U9100"),
            ("Comodoro Rivadavia", -45.87m, -67.50m, "U9000")
        ],
        ["Córdoba"] = [
            ("Córdoba", -31.42m, -64.18m, "X5000"),
            ("Villa María", -32.41m, -63.24m, "X5900")
        ],
        ["Corrientes"] = [
            ("Corrientes", -27.47m, -58.83m, "W3400")
        ],
        ["Entre Ríos"] = [
            ("Paraná", -31.73m, -60.52m, "E3100"),
            ("Concordia", -31.39m, -58.02m, "E3200")
        ],
        ["Formosa"] = [
            ("Formosa", -26.18m, -58.18m, "P3600")
        ],
        ["Jujuy"] = [
            ("San Salvador de Jujuy", -24.19m, -65.30m, "Y4600")
        ],
        ["La Pampa"] = [
            ("Santa Rosa", -36.62m, -64.28m, "L6300")
        ],
        ["La Rioja"] = [
            ("La Rioja", -29.41m, -66.85m, "F5300")
        ],
        ["Mendoza"] = [
            ("Mendoza", -32.89m, -68.83m, "M5500"),
            ("San Rafael", -34.62m, -68.33m, "M5600")
        ],
        ["Misiones"] = [
            ("Posadas", -27.37m, -55.90m, "N3300")
        ],
        ["Neuquén"] = [
            ("Neuquén", -38.95m, -68.06m, "Q8300")
        ],
        ["Río Negro"] = [
            ("Viedma", -40.81m, -63.00m, "R8500"),
            ("Bariloche", -41.13m, -71.31m, "R8400")
        ],
        ["Salta"] = [
            ("Salta", -24.79m, -65.41m, "A4400")
        ],
        ["San Juan"] = [
            ("San Juan", -31.54m, -68.54m, "J5400")
        ],
        ["San Luis"] = [
            ("San Luis", -33.30m, -66.34m, "D5700")
        ],
        ["Santa Cruz"] = [
            ("Río Gallegos", -51.63m, -69.22m, "Z9400")
        ],
        ["Santa Fe"] = [
            ("Santa Fe", -31.64m, -60.70m, "S3000"),
            ("Rosario", -32.95m, -60.65m, "S2000")
        ],
        ["Santiago del Estero"] = [
            ("Santiago del Estero", -27.79m, -64.26m, "G4200")
        ],
        ["Tierra del Fuego"] = [
            ("Ushuaia", -54.80m, -68.30m, "V9410")
        ],
        ["Tucumán"] = [
            ("San Miguel de Tucumán", -26.82m, -65.22m, "T4000")
        ],
        ["Ciudad Autónoma de Buenos Aires"] = [
            ("Buenos Aires", -34.60m, -58.38m, "C1000")
        ],
    };
}