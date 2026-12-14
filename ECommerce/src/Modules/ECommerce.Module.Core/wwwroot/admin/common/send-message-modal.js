/*global angular, toastr*/
(function () {
    'use strict';

    angular
        .module('simplAdmin.common')
        .component('sendMessageModal', {
            templateUrl: '_content/ECommerce.Module.Core/admin/common/send-message-modal.html',
            bindings: {
                isOpen: '=',
                recipients: '<',
                onSent: '&',
                onClose: '&'
            },
            controller: ['$http', '$timeout', '$element', '$window', SendMessageModalCtrl]
        });

    function SendMessageModalCtrl($http, $timeout, $element, $window) {
        var $ctrl = this;
        $ctrl.normalizedRecipients = [];
        $ctrl.sentToSummary = '';
        $ctrl.hasOverflow = false;
        $ctrl.showRecipientsDropdown = false;
        $ctrl.subject = '';
        $ctrl.content = '';
        $ctrl.isSending = false;

        function normalizeRecipients(list) {
            if (!angular.isArray(list)) {
                return [];
            }

            return list.map(function (item) {
                if (typeof item === 'string') {
                    return { id: null, name: item, email: '', phoneNumber: '', meta: '' };
                }

                var name = (item && (item.name || item.fullName || item.email || item.phoneNumber)) || 'Unknown';
                var metaParts = [];
                if (item && item.email && item.email !== name) {
                    metaParts.push(item.email);
                }
                if (item && item.phoneNumber && item.phoneNumber !== name) {
                    metaParts.push(item.phoneNumber);
                }

                return {
                    id: item && item.id ? item.id : null,
                    name: name,
                    email: (item && item.email) || '',
                    phoneNumber: (item && item.phoneNumber) || '',
                    meta: metaParts.join(' • ')
                };
            });
        }

        function checkSentToOverflow() {
            $timeout(function () {
                var textEl = $element[0].querySelector('.smm-sent-to-text');
                if (!textEl) {
                    $ctrl.hasOverflow = false;
                    return;
                }
                $ctrl.hasOverflow = textEl.scrollWidth > textEl.clientWidth + 1;
            }, 0);
        }

        function syncRecipients() {
            $ctrl.normalizedRecipients = normalizeRecipients($ctrl.recipients);
            $ctrl.sentToSummary = $ctrl.normalizedRecipients.map(function (r) {
                return r.name;
            }).join(', ');
            $ctrl.showRecipientsDropdown = false;
            if ($ctrl.isOpen) {
                checkSentToOverflow();
            }
        }

        $ctrl.$onInit = function () {
            angular.element($window).on('resize.smmOverflow', function () {
                if ($ctrl.isOpen) {
                    checkSentToOverflow();
                }
            });
        };

        $ctrl.$onDestroy = function () {
            angular.element($window).off('resize.smmOverflow');
        };

        $ctrl.$onChanges = function (changes) {
            if (changes.recipients || changes.isOpen) {
                syncRecipients();
                if (changes.isOpen && $ctrl.isOpen) {
                    $ctrl.subject = '';
                    $ctrl.content = '';
                    $ctrl.showRecipientsDropdown = false;
                    checkSentToOverflow();
                }
            }
        };

        $ctrl.toggleRecipientsDropdown = function ($event) {
            if ($event) {
                $event.stopPropagation();
            }
            $ctrl.showRecipientsDropdown = !$ctrl.showRecipientsDropdown;
        };

        $ctrl.onBackdropClick = function () {
            if ($ctrl.showRecipientsDropdown) {
                $ctrl.showRecipientsDropdown = false;
                return;
            }
            $ctrl.close();
        };

        $ctrl.close = function () {
            $ctrl.showRecipientsDropdown = false;
            $ctrl.isOpen = false;
            if ($ctrl.onClose) {
                $ctrl.onClose();
            }
        };

        $ctrl.send = function () {
            if (!$ctrl.normalizedRecipients.length) {
                toastr.error('Please select at least one recipient.');
                return;
            }
            if (!$ctrl.subject || !$ctrl.subject.trim()) {
                toastr.error('Subject is required.');
                return;
            }
            if (!$ctrl.content || !$ctrl.content.trim()) {
                toastr.error('Content is required.');
                return;
            }

            $ctrl.isSending = true;
            $http.post('api/messages/send', {
                recipients: $ctrl.normalizedRecipients.map(function (r) {
                    return {
                        id: r.id,
                        name: r.name,
                        email: r.email,
                        phoneNumber: r.phoneNumber
                    };
                }),
                subject: $ctrl.subject.trim(),
                content: $ctrl.content.trim()
            }).then(function (response) {
                $ctrl.isSending = false;
                toastr.success('Message sent successfully.');
                $ctrl.close();
                if ($ctrl.onSent) {
                    $ctrl.onSent({ message: response.data });
                }
            }).catch(function (response) {
                $ctrl.isSending = false;
                var errorMessage = (response && response.data && response.data.error) || 'Failed to send message.';
                toastr.error(errorMessage);
            });
        };
    }
})();
