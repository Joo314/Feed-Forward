using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;

namespace FeedForward.DAL.External.Push;

public class FcmPushSender : IPushSender
{
    private readonly FirebaseMessaging? _messaging;

    public FcmPushSender(FcmSettings settings)
    {
        if (!settings.IsConfigured)
            return;

        var app = FirebaseApp.GetInstance("feed-forward") ?? FirebaseApp.Create(new AppOptions
        {
#pragma warning disable CS0618 // FromFile is the documented way to load a service-account key file.
            Credential = GoogleCredential.FromFile(settings.CredentialsPath)
#pragma warning restore CS0618
        }, "feed-forward");
        _messaging = FirebaseMessaging.GetMessaging(app);
    }

    public bool IsConfigured => _messaging != null;

    public async Task<IReadOnlyList<string>> SendAsync(IReadOnlyList<string> tokens, string title, string body,
        IReadOnlyDictionary<string, string> data, CancellationToken cancellationToken = default)
    {
        if (_messaging == null || tokens.Count == 0)
            return Array.Empty<string>();

#pragma warning disable CS0618 // Tokens is still the documented field for FCM registration tokens.
        var response = await _messaging.SendEachForMulticastAsync(new MulticastMessage
        {
            Tokens = tokens.ToList(),
            Notification = new Notification { Title = title, Body = body },
            Data = data.ToDictionary(p => p.Key, p => p.Value)
        }, cancellationToken);
#pragma warning restore CS0618

        var stale = new List<string>();
        for (var i = 0; i < response.Responses.Count; i++)
        {
            var error = response.Responses[i].Exception?.MessagingErrorCode;
            if (error is MessagingErrorCode.Unregistered or MessagingErrorCode.InvalidArgument)
                stale.Add(tokens[i]);
        }
        return stale;
    }
}
