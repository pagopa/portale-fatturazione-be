using System.IdentityModel.Tokens.Jwt;
using PortaleFatture.BE.Api.Infrastructure;
using PortaleFatture.BE.Api.Modules.SEND.Auth.Extensions;
using PortaleFatture.BE.Core.Auth;
using PortaleFatture.BE.Core.Auth.PagoPA;
using PortaleFatture.BE.Core.Common;
using PortaleFatture.BE.Infrastructure.Common.Identity;
using PortaleFatture.BE.Infrastructure.Gateway;

namespace PortaleFatture.BE.UnitTest;

/// <summary>
/// Login admin (<c>POST api/v2/auth/pagopa/login</c>, PF-908): <see cref="AuthExtensions.MapperPagoPAProfili"/>
/// emette un profilo per prodotto, ciascuno con JWT e nonce propri. Il frontend fa scegliere il prodotto
/// e usa quel token per tutte le chiamate successive, quindi ogni profilo deve portare il SUO prodotto
/// sia nel claim del JWT (letto da <c>api/auth/profilo</c>) sia nel nonce (verificato dal
/// NonceMultiTabsMiddleware): un prodotto sbagliato nel nonce darebbe 419 su ogni chiamata.
/// </summary>
[Category("Autenticazione")]
public class LoginPagoPAProfiliTests
{
    private const string Secret = "chiave-di-test-lunga-almeno-32-caratteri!";
    private readonly AesEncryption _encryption = new("chiave-di-test-32-caratteri-1234");

    private static AuthenticationInfo AuthPagoPA() => new()
    {
        Id = "utente-admin-test",
        Ruolo = Ruolo.ADMIN,
        DescrizioneRuolo = "Amministratore",
        Profilo = "PAGOPA",
        GruppoRuolo = "gruppo-test",
        Auth = AuthType.PAGOPA,
        Email = "admin@test.invalid"
    };

    private static readonly List<string> TutteAccese = [.. FeatureFlags.Tutti];

    private List<ProfileInfo> Login(List<string>? featureAccese = null) => AuthPagoPA().MapperPagoPAProfili(
        new IdentityUsersService(),
        new JwtTokenService("test-audience", "test-issuer", Secret),
        _encryption,
        featureAccese ?? TutteAccese);

    [Test, Category("RTP")]
    public void MapperPagoPAProfili_ShouldRestituire_QuattroProfili_NellOrdine_PagoPA_SEND_AppIO_RTP()
    {
        var prodotti = Login().Select(p => p.Prodotto);

        Assert.That(prodotti, Is.EqualTo(new[] { ProductRoles.pagoPA, ProductRoles.SEND, ProductRoles.AppIO, ProductRoles.PagoPARtp }),
            "l'ordine storico (pagoPA, SEND) va preservato: APP IO e poi RTP si aggiungono in coda");
    }

    [Test]
    public void AppIO_ShouldAvere_CodiceProdottoSelfCare()
    {
        Assert.That(ProductRoles.AppIO, Is.EqualTo("prod-appio"));
    }

    [Test, Category("RTP")]
    public void PagoPARtp_ShouldAvere_CodiceProdotto()
    {
        Assert.That(ProductRoles.PagoPARtp, Is.EqualTo("prod-pagopa-rtp"));
    }

    [Test]
    public void MapperPagoPAProfili_OgniJwt_ShouldPortare_IlProdottoDelProprioProfilo()
    {
        var handler = new JwtSecurityTokenHandler();

        Assert.Multiple(() =>
        {
            foreach (var profilo in Login())
            {
                var claimProdotto = handler.ReadJwtToken(profilo.JWT)
                    .Claims.Single(c => c.Type == CustomClaim.Prodotto).Value;
                Assert.That(claimProdotto, Is.EqualTo(profilo.Prodotto), $"JWT del profilo {profilo.Prodotto}");
            }
        });
    }

    [Test]
    public void MapperPagoPAProfili_OgniNonce_ShouldVerificare_SoloIlProprioProdotto()
    {
        var profili = Login();

        Assert.Multiple(() =>
        {
            foreach (var profilo in profili)
            {
                var nonce = _encryption.DecryptString(profilo.Nonce!);
                foreach (var prodotto in profili.Select(p => p.Prodotto))
                {
                    var identita = new AuthenticationInfo { Id = profilo.Id, IdEnte = profilo.IdEnte, Prodotto = prodotto };
                    Assert.That(identita.Verify(nonce), Is.EqualTo(prodotto == profilo.Prodotto),
                        $"nonce del profilo {profilo.Prodotto} verificato con il prodotto {prodotto}");
                }
            }
        });
    }

    [Test]
    public void MapperPagoPAProfili_ShouldEmettere_TokenDistinti()
    {
        var jwt = Login().Select(p => p.JWT).ToList();

        Assert.That(jwt, Is.Unique);
    }

    // --- feature flag (PF-550, PF-735): flag assente = spento ---

    [Test]
    public void MapperPagoPAProfili_FlagAppIOSpento_ShouldNonEmettere_IlProfiloAppIO()
    {
        var prodotti = Login([FeatureFlags.InvioSap]).Select(p => p.Prodotto);

        Assert.That(prodotti, Is.EqualTo(new[] { ProductRoles.pagoPA, ProductRoles.SEND }),
            "con APP IO spento il FE non deve poter scegliere un prodotto le cui rotte rispondono 404");
    }

    [Test, Category("RTP")]
    public void MapperPagoPAProfili_FlagRTPSpento_ShouldNonEmettere_IlProfiloRTP()
    {
        var prodotti = Login([FeatureFlags.AppIO, FeatureFlags.InvioSap, FeatureFlags.InvioSapLegacy]).Select(p => p.Prodotto);

        Assert.That(prodotti, Is.EqualTo(new[] { ProductRoles.pagoPA, ProductRoles.SEND, ProductRoles.AppIO }),
            "con RTP spento il FE non deve poter scegliere un prodotto le cui rotte rispondono 404");
    }

    [Test, Category("RTP")]
    public void MapperPagoPAProfili_SoloRTPAcceso_ShouldEmettere_RTPSenzaAppIO()
    {
        var prodotti = Login([FeatureFlags.RTP]).Select(p => p.Prodotto);

        Assert.That(prodotti, Is.EqualTo(new[] { ProductRoles.pagoPA, ProductRoles.SEND, ProductRoles.PagoPARtp }));
    }

    [Test]
    public void MapperPagoPAProfili_NessunFlag_ShouldEmettere_PagoPAeSEND_SenzaFeature()
    {
        var profili = Login([]);

        Assert.Multiple(() =>
        {
            Assert.That(profili.Select(p => p.Prodotto), Is.EqualTo(new[] { ProductRoles.pagoPA, ProductRoles.SEND }));
            Assert.That(profili.Select(p => p.Features), Has.All.Empty, "un flag spento non compare nell'elenco");
        });
    }

    [Test]
    public void MapperPagoPAProfili_OgniProfilo_ShouldPortare_LeFeatureAccese()
    {
        var profili = Login();

        Assert.That(profili.Select(p => p.Features), Has.All.EqualTo(TutteAccese));
    }

    [Test]
    public void MapperPagoPA_LoginV1_ShouldPortare_LeFeatureAccese()
    {
        var profilo = AuthPagoPA().MapperPagoPA(
            new IdentityUsersService(),
            new JwtTokenService("test-audience", "test-issuer", Secret),
            _encryption,
            [FeatureFlags.InvioSap]);

        Assert.Multiple(() =>
        {
            Assert.That(profilo.Prodotto, Is.EqualTo(ProductRoles.SEND));
            Assert.That(profilo.Features, Is.EqualTo(new[] { FeatureFlags.InvioSap }));
        });
    }
}
