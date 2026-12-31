using System;
using System.Collections.Generic;
using System.Text;
using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

namespace Aspire.Hosting.ApplicationModel;

[AspireExport]
public sealed class PailinkWebResource([ResourceName] string name)
    : ContainerResource(name), IResourceWithConnectionString
{
    internal const string HttpEndpointName = "http";
    internal const string HttpsEndpointName = "https";

    // An EndpointReference is a core Aspire type used for keeping
    // track of endpoint details in expressions. Simple literal values cannot
    // be used because endpoints are not known until containers are launched.
    private EndpointReference? _httpReference;

    public EndpointReference HttpEndpoint =>
        _httpReference ??= new(this, HttpsEndpointName);

    public ReferenceExpression ConnectionStringExpression =>
         ReferenceExpression.Create(
            $"https://{HttpEndpoint.Property(EndpointProperty.HostAndPort)}"
        );
}