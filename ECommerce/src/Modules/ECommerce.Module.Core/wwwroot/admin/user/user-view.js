/*global angular, toastr*/
(function () {
    'use strict';

    angular
        .module('simplAdmin.core')
        .controller('UserViewCtrl', ['$http', '$stateParams', 'userService', 'translateService', UserViewCtrl]);

    function UserViewCtrl($http, $stateParams, userService, translateService) {
        var vm = this;
        vm.translate = translateService;
        vm.userId = $stateParams.id;
        vm.isLoading = true;
        vm.details = null;
        vm.isVerificationModalOpen = false;
        vm.isRejectMode = false;
        vm.rejectionReason = '';
        vm.isSubmittingDecision = false;

        vm.getInitials = function getInitials(name) {
            if (!name) {
                return 'U';
            }
            var parts = name.trim().split(/\s+/);
            return parts.slice(0, 2).map(function (p) {
                return p.charAt(0).toUpperCase();
            }).join('');
        };

        vm.formatAddress = function formatAddress(b) {
            if (!b) {
                return '-';
            }
            var parts = [b.village, b.tehsil, b.district, b.state, b.pincode].filter(function (p) {
                return !!p;
            });
            return parts.length ? parts.join(', ') : '-';
        };

        function load() {
            vm.isLoading = true;
            userService.getUserDetails(vm.userId)
                .then(function (response) {
                    vm.details = response.data;
                })
                .catch(function (response) {
                    var msg = (response && response.data && response.data.error) || 'Failed to load user details.';
                    toastr.error(msg);
                })
                .finally(function () {
                    vm.isLoading = false;
                });
        }

        vm.openVerificationModal = function openVerificationModal() {
            vm.isRejectMode = false;
            vm.rejectionReason = '';
            vm.isVerificationModalOpen = true;
        };

        vm.closeVerificationModal = function closeVerificationModal() {
            if (vm.isSubmittingDecision) {
                return;
            }
            vm.isVerificationModalOpen = false;
            vm.isRejectMode = false;
            vm.rejectionReason = '';
        };

        vm.approveVendor = function approveVendor() {
            if (!vm.details || !vm.details.vendor || vm.isSubmittingDecision) {
                return;
            }
            vm.isSubmittingDecision = true;
            $http.post('api/vendors/' + vm.details.vendor.id + '/approve')
                .then(function () {
                    toastr.success('Vendor approved and activated.');
                    vm.isVerificationModalOpen = false;
                    load();
                })
                .catch(function (response) {
                    var msg = (response && response.data && response.data.error) || 'Failed to approve vendor.';
                    toastr.error(msg);
                })
                .finally(function () {
                    vm.isSubmittingDecision = false;
                });
        };

        vm.rejectVendor = function rejectVendor() {
            if (!vm.details || !vm.details.vendor || vm.isSubmittingDecision) {
                return;
            }
            if (!vm.rejectionReason || !vm.rejectionReason.trim()) {
                toastr.error('Please enter a reason for rejection.');
                return;
            }
            vm.isSubmittingDecision = true;
            $http.post('api/vendors/' + vm.details.vendor.id + '/reject', {
                reason: vm.rejectionReason.trim()
            })
                .then(function () {
                    toastr.success('Vendor verification rejected.');
                    vm.isVerificationModalOpen = false;
                    vm.isRejectMode = false;
                    load();
                })
                .catch(function (response) {
                    var msg = (response && response.data && response.data.error) || 'Failed to reject vendor.';
                    toastr.error(msg);
                })
                .finally(function () {
                    vm.isSubmittingDecision = false;
                });
        };

        load();
    }
})();
