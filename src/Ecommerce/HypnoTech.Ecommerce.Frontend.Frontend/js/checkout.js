//checkout.js
function CheckoutItemViewModel(data) {
    CartItemViewModel.call(this, data);
}

function CountryViewModel(data) {
    var self = this;

    self.name = ko.observable(data.displayText);
    self.code = ko.observable(data.code);
}

function DeliveryOptionsViewModel(text, value) {
    var self = this;

    self.text = ko.observable(text);
    self.value = ko.observable(value);
}

function CheckoutViewModel(countries, retry) {
    var self = this;

    //Address Fields
    var address = retry?.address || {};
    self.name = ko.observable(address.name || "").extend({ required: true });
    self.address1 = ko.observable(address.address1 || "").extend({ required: true });
    self.address2 = ko.observable(address.address2 || "");
    self.town = ko.observable(address.town || "").extend({ required: true });
    self.countryCode = ko.observable(address.countryCode || null).extend({ required: true });
    self.postalCode = ko.observable(address.postalCode || ""); // paypal validation
    self.region = ko.observable(address.region || "").extend({ required: true });
    self.countries = ko.observableArray([]);

    self.errors = ko.validation.group(self);

    //Cart
    self.items = ko.observableArray([]);
    self.unavailable = new UnavailableItemsViewModel();
    self.deliveryUnavailable = ko.observable(false);
    self.promotion = new PromotionCodeViewModel();
    self.subTotal = ko.observable(0);
    self.discount = ko.observable(0);
    self.formattedDiscount = ko.pureComputed(function () {
        return utilities.formatCurrency(self.discount());
    });
    self.postage = ko.observable(0);
    self.total = ko.observable(0);

    for (var j = 0; j < countries.length; j++) {
        self.countries.push(new CountryViewModel(countries[j]));
    }

    self.deliveryOptions = ko.observableArray([]);
    self.specialDelivery = ko.observable(false);
    self.trackingSurcharge = ko.observable(null);
    self.showPostage = ko.pureComputed(function () {
        return self.deliveryOptions().length > 0;
    });

    self.formattedTrackingSurcharge = ko.pureComputed(function () {
        return utilities.formatCurrency(self.trackingSurcharge() || 0);
    });

    function updateDelivery(calculation) {
        var options = [];
        var surcharge = calculation ? calculation.trackingSurcharge : null;
        self.trackingSurcharge(surcharge);
        self.postage(calculation ? calculation.postage : 0);
        self.total(calculation ? calculation.total : 0);
        if (calculation) {
            var standard = calculation.deliveryDiscount ? "Free standard delivery" : "Standard delivery (" + self.formattedPostage() + ")";
            options.push(new DeliveryOptionsViewModel(standard, false));
            if (surcharge != null) {
                var tracked = utilities.formatCurrency(calculation.postage + surcharge);
                options.push(new DeliveryOptionsViewModel("Tracked delivery (" + tracked + ")", true));
            }
        }
        self.deliveryOptions(options);
        self.specialDelivery(!!(calculation && calculation.tracked));
    }

    self.formattedSubtotal = ko.pureComputed(function () {
        return utilities.formatCurrency(self.subTotal());
    });

    self.formattedPostage = ko.pureComputed(function () {
        return utilities.formatCurrency(self.postage());
    });

    self.formattedTotal = ko.pureComputed(function () {
        return utilities.formatCurrency(self.total());
    });

    var checkoutStarted = false;
    var calculationRequest;
    var requestedTracking;
    self.calculating = ko.observable(false);
    self.calculationError = ko.observable("");
    self.retryCalculation = function () {
        populateCheckout(requestedTracking);
    };

    function calculationFailed(_, status) {
        if (status !== "abort") {
            self.deliveryUnavailable(true);
            self.calculationError("We couldn’t update your order total. Please retry before paying.");
            updateDelivery(null);
        }
    }

    function populateCheckout(tracked) {
        if (calculationRequest) {
            calculationRequest.abort();
        }
        var cart = readCartFromCookie();
        var hasCountry = !!self.countryCode();
        var promotionCode = self.promotion.read();
        if (cart && cart.length) {
            self.calculating(true);
            requestedTracking = tracked || self.specialDelivery();
            calculationRequest = ajax.post(hasCountry ? "/Checkout/GetDetails" : "/Basket/GetDetails",
                {
                    specialDelivery: requestedTracking,
                    countryCode: self.countryCode(),
                    promotionCode: promotionCode,
                    items: cart
                }, calculationFailed).done(function (data) {
                    self.calculationError("");
                    self.deliveryUnavailable(!data);
                    self.unavailable.items(data?.unavailableItems || []);
                    if (!data) {
                        updateDelivery(null);
                        return;
                    }
                    self.items([]);
                    for (var i = 0; i < data.items.length; i++) {
                        self.items.push(new CheckoutItemViewModel(data.items[i]));
                    }

                    self.subTotal(data.subTotal);
                    self.discount(data.discount || 0);
                    self.promotion.update(data);
                    updateDelivery(hasCountry ? data : null);
                    if (!checkoutStarted && self.items().length && !self.unavailable.items().length &&
                        Cookies.get(cookieName) === JSON.stringify(cart)) {
                        checkoutStarted = true;
                        events.notify?.("checkout:started");
                    }
                }).always(function () {
                    self.calculating(false);
                });
        } else {
            self.items([]);
            self.unavailable.items([]);
            self.deliveryUnavailable(false);
            self.calculationError("");
            self.subTotal(0);
            self.discount(0);
            updateDelivery(null);
        }
    }

    self.processing = ko.observable(false);
    self.paymentError = ko.observable("");
    self.stripeActive = ko.observable(false);
    var embeddedCheckout;

    function paymentFailed(message, notify = true) {
        if (notify) {
            events.notify?.("checkout:paymentFailed");
        }
        self.processing(false);
        self.paymentError(message);
        if (!document.getElementById("payment-error")) {
            $("<span class='text-danger d-block'>").text(message).insertAfter("#zip");
        }
    }

    function pay(url, onSuccess, consent) {
        if (self.processing() || self.calculating() || self.unavailable.items().length || self.deliveryUnavailable()) {
            return;
        }
        $("#zip ~ .text-danger").remove();
        self.paymentError("");
        if (self.errors().length > 0) {
            self.errors.showAllMessages();
            return;
        }
        var cart = readCartFromCookie();
        if (!cart || !cart.length) {
            self.items([]);
            return;
        }
        self.processing(true);
        ajax.post(url, {
            summary: {
                ...(consent ? { mailingListConsent: consent } : {}),
                expectedTotal: self.total(),
                promotionCode: self.promotion.submitted(),
                specialDelivery: self.specialDelivery(),
                countryCode: self.countryCode(),
                items: cart
            },
            address: {
                name: self.name(),
                address1: self.address1(),
                address2: self.address2(),
                town: self.town(),
                countryCode: self.countryCode(),
                postalCode: self.postalCode(),
                region: self.region()
            }
        }, function (request, status) {
            paymentFailed("Could not start payment. Please try again.", status !== "abort" && request.status !== 0);
        }).done(function (data) {
            if (data.status === "SUCCESS") {
                onSuccess(data);
            } else {
                paymentFailed(data.validationMessage);
                events.trigger("cart:updated");
            }
        });
    }

    self.payWithPaypal = function () {
        pay("/Checkout/Pay", function (data) {
            Cookies.set("paypal_payment_id", data.order.paymentId);
            if (data.redirectUrl) {
                events.notify?.("checkout:paymentStarted");
            }
            window.location = data.redirectUrl;
        });
    };

    self.payWithStripe = function () {
        pay("/Checkout/PayWithStripe", async function (data) {
            try {
                if (!window.Stripe) {
                    await new Promise(function (resolve, reject) {
                        var script = document.createElement("script");
                        script.src = "https://js.stripe.com/endive/stripe.js";
                        script.onload = resolve;
                        script.onerror = reject;
                        document.head.appendChild(script);
                    });
                }
                embeddedCheckout = await window.Stripe(data.publishableKey).createEmbeddedCheckoutPage({
                    fetchClientSecret: async function () { return data.clientSecret; }
                });
                self.stripeActive(true);
                await embeddedCheckout.mount("#stripe-checkout");
            } catch (error) {
                self.editDelivery();
                paymentFailed("Could not load Stripe. Check your connection and try again.");
                return;
            }
            events.notify?.("checkout:paymentStarted");
            document.getElementById("stripe-checkout").scrollIntoView();
        }, document.querySelector("[data-mailing-list]:checked")?.value);
    };

    self.editDelivery = function () {
        if (embeddedCheckout) {
            embeddedCheckout.destroy();
            embeddedCheckout = null;
        }
        self.stripeActive(false);
        self.processing(false);
    };

    self.decreaseQuantity = function (item) {
        self.removeItem(item, true);
    };

    self.increaseQuantity = function (item) {
        var cart = readCartFromCookie();
        cart.push({
            merchId: item.merchId(),
            optionId: item.optionId()
        });
        writeCartToCookie(cart, cart.length - 1);
        events.trigger("cart:updated");
    };

    self.removeAll = function (item) {
        self.removeItem(item, false);
    };

    self.removeItem = function (item, removeOne) {
        removeCartUnits(item, removeOne ? 1 : item.quantity());
    };

    self.clearCart = function () {
        writeCartToCookie([], readCartFromCookie().length);
        events.trigger("cart:updated");
    };

    self.specialDelivery.subscribe(function (tracked) {
        if (!self.calculating() && self.trackingSurcharge() != null) {
            history.replaceState({ ...history.state, hypnoTechTracked: tracked }, "");
            populateCheckout();
        }
    });

    window.addEventListener("pageshow", function () {
        // History navigation can restore the fields after pageshow without firing change.
        setTimeout(function () {
            $("input[data-bind], select[data-bind]").filter(function () {
                return this.value && ko.dataFor(this) === self;
            }).trigger("change");
        }, 0);
    });

    $(document).ready(function () {
        updateCookieName();
        // Let the basket and any preselected country initialise before quoting once.
        events.on("cart:updated", function () {
            if (self.stripeActive()) {
                self.editDelivery();
            }
            populateCheckout();
        });
        self.countryCode.subscribe(function (country) {
            populateCheckout(country && !self.showPostage() && history.state?.hypnoTechTracked);
        });
        populateCheckout(retry?.tracked);
    });
}
