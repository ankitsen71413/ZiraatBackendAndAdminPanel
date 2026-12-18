/*global angular, toastr*/
(function () {
    'use strict';

    angular
        .module('simplAdmin.core')
        .controller('UserFullEditCtrl', ['$http', '$q', '$state', '$stateParams', 'Upload', 'userService', 'translateService', UserFullEditCtrl]);

    function UserFullEditCtrl($http, $q, $state, $stateParams, Upload, userService, translateService) {
        var vm = this;
        vm.translate = translateService;
        vm.userId = $stateParams.id;
        vm.isLoading = true;
        vm.isSaving = false;

        var nowDate = new Date();
        vm.todayDate = nowDate.getFullYear() + '-' + String(nowDate.getMonth() + 1).padStart(2, '0') + '-' + String(nowDate.getDate()).padStart(2, '0');

        vm.roles = [];
        vm.vendors = [];
        vm.customerGroups = [];
        vm.statusOptions = ['Active', 'Unpaid', 'UnderVerification', 'Rejected', 'Disabled', 'Inactive'];

        var statesRaw = [];
        var locationsJson = {};
        vm.locationOptions = {
            states: [],
            districts: [],
            tehsils: []
        };

        vm.hasSection = {
            business: false,
            licensing: false,
            operational: false,
            financial: false,
            support: false
        };

        vm.form = {
            user: { fullName: '', email: '', phoneNumber: '', vendorId: null, roleIds: [], customerGroupIds: [] },
            profile: { fullName: '', email: '', phone: '', age: null, gender: '', profilePic: '' },
            vendor: { name: '', email: '', status: 'Inactive', rejectionReason: '' },
            business: { shopName: '', ownerName: '', contactNumberPrimary: '', contactNumberAlternate: '', email: '', village: '', tehsil: '', district: '', state: '', pincode: '' },
            licensing: { gstNumber: '', panNumber: '', licenses: [] },
            operational: { yearsInBusiness: null, deliveryServiceAvailable: false, avgMonthlySalesVolume: '', serviceAreasText: '', companyTieupsText: '' },
            financial: { upiAvailable: false, creditFacility: false, sellingViaZiraat: false, bankDetails: [] },
            support: { advisorySupport: false, fieldStaffAvailable: false, fieldStaffCount: null, deliveryRange: null, computerAvailable: false, afterSalesService: '' }
        };

        function isBlank(val) {
            return val === null || val === undefined || String(val).trim() === '';
        }

        function trimOrNull(val) {
            if (val === null || val === undefined) return null;
            var s = String(val).trim();
            return s === '' ? null : s;
        }

        function cleanDisplayEmail(email) {
            var s = email ? String(email).trim() : '';
            if (!s || /(?:@|\.)cod(?:e?s?)trix\.com$/i.test(s)) {
                return '';
            }
            return s;
        }

        function hasMeaningfulBusiness(b) {
            if (!b) return false;
            return !isBlank(b.shopName) || !isBlank(b.ownerName) || !isBlank(b.email) ||
                !isBlank(b.contactNumberPrimary) || !isBlank(b.village) || !isBlank(b.tehsil) ||
                !isBlank(b.district) || !isBlank(b.state) || !isBlank(b.pincode);
        }

        function hasMeaningfulLicensing(l) {
            if (!l) return false;
            return !isBlank(l.gstNumber) || !isBlank(l.panNumber) ||
                (Array.isArray(l.licenses) && l.licenses.length > 0);
        }

        function hasMeaningfulOperational(o) {
            if (!o) return false;
            return (o.yearsInBusiness !== null && o.yearsInBusiness !== undefined && o.yearsInBusiness !== '') ||
                !isBlank(o.avgMonthlySalesVolume) ||
                !!o.deliveryServiceAvailable ||
                (Array.isArray(o.serviceAreas) && o.serviceAreas.length > 0) ||
                (Array.isArray(o.companyTieups) && o.companyTieups.length > 0);
        }

        function hasMeaningfulFinancial(f) {
            if (!f) return false;
            return !!f.upiAvailable || !!f.creditFacility || !!f.sellingViaZiraat ||
                (Array.isArray(f.bankDetails) && f.bankDetails.length > 0);
        }

        function hasMeaningfulSupport(s) {
            if (!s) return false;
            return !!s.advisorySupport || !!s.fieldStaffAvailable || !!s.computerAvailable ||
                (s.fieldStaffCount !== null && s.fieldStaffCount !== undefined && s.fieldStaffCount !== '') ||
                (s.deliveryRange !== null && s.deliveryRange !== undefined && s.deliveryRange !== '') ||
                !isBlank(s.afterSalesService);
        }

        vm.getInitials = function (name) {
            if (!name) return 'U';
            return name.trim().split(/\s+/).slice(0, 2).map(function (p) {
                return p.charAt(0).toUpperCase();
            }).join('');
        };

        vm.toggleRole = function (roleId) {
            var idx = vm.form.user.roleIds.indexOf(roleId);
            if (idx > -1) vm.form.user.roleIds.splice(idx, 1);
            else vm.form.user.roleIds.push(roleId);
        };

        vm.toggleCustomerGroup = function (groupId) {
            var idx = vm.form.user.customerGroupIds.indexOf(groupId);
            if (idx > -1) vm.form.user.customerGroupIds.splice(idx, 1);
            else vm.form.user.customerGroupIds.push(groupId);
        };

        vm.onDeliveryServiceToggle = function () {
            if (!vm.form.operational.deliveryServiceAvailable) {
                vm.form.operational.serviceAreasText = '';
            }
        };

        vm.onFieldStaffToggle = function () {
            if (!vm.form.support.fieldStaffAvailable) {
                vm.form.support.fieldStaffCount = 0;
            }
        };

        vm.addLicense = function () {
            vm.form.licensing.licenses.push({
                id: 0,
                licenseType: '',
                licenseNumber: '',
                startDate: null,
                expiryDate: null,
                licenseDocument: { fileName: '', fileUrl: '' },
                additionalDocuments: []
            });
        };

        vm.removeLicense = function (index) {
            vm.form.licensing.licenses.splice(index, 1);
        };

        vm.addSupportingDoc = function (lic) {
            if (!lic.additionalDocuments) lic.additionalDocuments = [];
            lic.additionalDocuments.push({ documentType: '', fileName: '', fileUrl: '' });
        };

        vm.removeSupportingDoc = function (lic, index) {
            lic.additionalDocuments.splice(index, 1);
        };

        vm.addBank = function () {
            vm.form.financial.bankDetails.push({
                bankName: '',
                accountHolderName: '',
                accountNumber: '',
                ifscCode: '',
                branchName: '',
                isActive: true
            });
        };

        vm.removeBank = function (index) {
            vm.form.financial.bankDetails.splice(index, 1);
        };

        function uploadAdminFile(file, category) {
            return Upload.upload({
                url: 'api/FileUpload/upload',
                data: {
                    File: file,
                    UserType: 'supplier',
                    UserId: vm.userId,
                    FileCategory: category || 'documents'
                }
            }).then(function (resp) {
                var url = typeof resp.data === 'string'
                    ? resp.data
                    : (resp.data && (resp.data.fileUrl || resp.data.url)) || '';
                return url;
            });
        }

        vm.uploadProfilePic = function (file) {
            if (!file) return;
            uploadAdminFile(file, 'profile').then(function (url) {
                if (url) {
                    vm.form.profile.profilePic = url;
                    toastr.success('Profile picture uploaded.');
                } else {
                    toastr.error('Failed to upload profile picture.');
                }
            }).catch(function () {
                toastr.error('Failed to upload profile picture.');
            });
        };

        vm.uploadLicenseDoc = function (file, lic) {
            if (!file) return;
            uploadAdminFile(file, 'documents').then(function (url) {
                if (url) {
                    lic.licenseDocument = { fileName: file.name, fileUrl: url };
                    toastr.success('Licence document uploaded.');
                } else {
                    toastr.error('Failed to upload licence document.');
                }
            }).catch(function () {
                toastr.error('Failed to upload licence document.');
            });
        };

        vm.uploadAdditionalDoc = function (file, doc) {
            if (!file) return;
            uploadAdminFile(file, 'documents').then(function (url) {
                if (url) {
                    doc.fileName = file.name;
                    doc.fileUrl = url;
                    toastr.success('Supporting document uploaded.');
                } else {
                    toastr.error('Failed to upload supporting document.');
                }
            }).catch(function () {
                toastr.error('Failed to upload supporting document.');
            });
        };

        function parseDate(val) {
            return val ? new Date(val) : null;
        }

        function splitCsv(text) {
            if (!text) return [];
            return text.split(',').map(function (s) { return s.trim(); }).filter(function (s) { return !!s; });
        }

        function validateVisibleSections() {
            if (isBlank(vm.form.user.fullName)) {
                return 'User Full Name is required.';
            }

            if (vm.hasSection.business) {
                var b = vm.form.business;
                if (isBlank(b.shopName) || isBlank(b.ownerName) ||
                    isBlank(b.village) || isBlank(b.tehsil) || isBlank(b.district) ||
                    isBlank(b.state) || isBlank(b.pincode)) {
                    return 'Please fill all required Shop & Business Details fields.';
                }
                if (!/^[1-9][0-9]{5}$/.test(String(b.pincode).trim())) {
                    return 'Enter a valid 6-digit Pincode.';
                }
                if (!isBlank(b.contactNumberPrimary) && !/^[0-9]{10}$/.test(String(b.contactNumberPrimary).trim())) {
                    return 'Primary Contact must be a valid 10-digit number.';
                }
                if (!isBlank(b.contactNumberAlternate) && !/^[0-9]{10}$/.test(String(b.contactNumberAlternate).trim())) {
                    return 'Alternate Contact must be a valid 10-digit number.';
                }
            }

            if (vm.hasSection.licensing) {
                var licenses = vm.form.licensing.licenses || [];
                var todayStart = new Date(nowDate.getFullYear(), nowDate.getMonth(), nowDate.getDate());
                for (var i = 0; i < licenses.length; i++) {
                    var lic = licenses[i];
                    if (isBlank(lic.licenseType) || isBlank(lic.licenseNumber) || !lic.startDate || !lic.expiryDate) {
                        return 'Please fill Type, Licence Number, Start Date, and Expiry Date for all licences.';
                    }
                    var startD = new Date(lic.startDate);
                    var expiryD = new Date(lic.expiryDate);
                    var startDay = new Date(startD.getFullYear(), startD.getMonth(), startD.getDate());
                    var expiryDay = new Date(expiryD.getFullYear(), expiryD.getMonth(), expiryD.getDate());
                    if (startDay > todayStart) {
                        return 'Licence Start Date cannot be after today.';
                    }
                    if (expiryDay < todayStart) {
                        return 'Licence Expiry Date cannot be before today.';
                    }
                    if (startD >= expiryD) {
                        return 'Licence Expiry Date must be after Start Date.';
                    }
                    if (!lic.licenseDocument || isBlank(lic.licenseDocument.fileUrl)) {
                        return 'Licence Document is required for each licence.';
                    }
                }
            }

            if (vm.hasSection.operational) {
                var o = vm.form.operational;
                if (o.yearsInBusiness === null || o.yearsInBusiness === undefined || o.yearsInBusiness === '' || Number(o.yearsInBusiness) < 1) {
                    return 'Years in Business must be at least 1.';
                }
                // if (o.deliveryServiceAvailable && splitCsv(o.serviceAreasText).length === 0) {
                //     return 'Service Areas are required when Delivery Service is available.';
                // }
            }

            if (vm.hasSection.financial) {
                var banks = vm.form.financial.bankDetails || [];
                for (var j = 0; j < banks.length; j++) {
                    var bk = banks[j];
                    if (isBlank(bk.bankName) || isBlank(bk.accountHolderName) || isBlank(bk.accountNumber) || isBlank(bk.ifscCode)) {
                        return 'Please fill Bank Name, Account Holder, Account Number, and IFSC for all bank rows.';
                    }
                }
            }

            if (vm.hasSection.support) {
                var s = vm.form.support;
                // if (s.deliveryRange === null || s.deliveryRange === undefined || s.deliveryRange === '' || Number(s.deliveryRange) < 1) {
                //     return 'Delivery Range (sq km) is required.';
                // }
                if (isBlank(s.afterSalesService)) {
                    return 'After-Sales Service is required.';
                }
                if (s.fieldStaffAvailable && (s.fieldStaffCount === null || s.fieldStaffCount === undefined || s.fieldStaffCount === '' || Number(s.fieldStaffCount) < 0)) {
                    return 'Field Staff Count is required when Field Staff is available.';
                }
            }

            return null;
        }

        vm.save = function () {
            if (vm.isSaving) return;

            var validationError = validateVisibleSections();
            if (validationError) {
                toastr.error(validationError);
                return;
            }

            vm.isSaving = true;

            var payload = {
                user: {
                    fullName: trimOrNull(vm.form.user.fullName),
                    email: trimOrNull(vm.form.user.email),
                    phoneNumber: trimOrNull(vm.form.user.phoneNumber),
                    vendorId: vm.form.user.vendorId || null,
                    roleIds: vm.form.user.roleIds,
                    customerGroupIds: vm.form.user.customerGroupIds
                },
                profile: {
                    fullName: trimOrNull(vm.form.user.fullName),
                    email: trimOrNull(vm.form.user.email),
                    phone: trimOrNull(vm.form.user.phoneNumber),
                    age: vm.form.profile.age ? parseInt(vm.form.profile.age, 10) : null,
                    gender: trimOrNull(vm.form.profile.gender),
                    profilePic: trimOrNull(vm.form.profile.profilePic)
                },
                vendor: null,
                business: vm.hasSection.business ? {
                    shopName: trimOrNull(vm.form.business.shopName),
                    ownerName: trimOrNull(vm.form.business.ownerName),
                    contactNumberPrimary: trimOrNull(vm.form.business.contactNumberPrimary),
                    contactNumberAlternate: trimOrNull(vm.form.business.contactNumberAlternate),
                    email: trimOrNull(vm.form.business.email),
                    village: trimOrNull(vm.form.business.village),
                    tehsil: trimOrNull(vm.form.business.tehsil),
                    district: trimOrNull(vm.form.business.district),
                    state: trimOrNull(vm.form.business.state),
                    pincode: trimOrNull(vm.form.business.pincode)
                } : null,
                licensing: vm.hasSection.licensing ? {
                    gstNumber: trimOrNull(vm.form.licensing.gstNumber),
                    panNumber: trimOrNull(vm.form.licensing.panNumber),
                    licenses: (vm.form.licensing.licenses || []).map(function (l) {
                        return {
                            id: l.id || 0,
                            licenseType: trimOrNull(l.licenseType),
                            licenseNumber: trimOrNull(l.licenseNumber),
                            startDate: l.startDate ? new Date(l.startDate).toISOString() : null,
                            expiryDate: l.expiryDate ? new Date(l.expiryDate).toISOString() : null,
                            licenseDocument: l.licenseDocument && (l.licenseDocument.fileUrl || l.licenseDocument.fileName) ? l.licenseDocument : null,
                            additionalDocuments: l.additionalDocuments || []
                        };
                    })
                } : null,
                operational: vm.hasSection.operational ? {
                    yearsInBusiness: vm.form.operational.yearsInBusiness != null && vm.form.operational.yearsInBusiness !== '' ? parseInt(vm.form.operational.yearsInBusiness, 10) : null,
                    deliveryServiceAvailable: !!vm.form.operational.deliveryServiceAvailable,
                    avgMonthlySalesVolume: trimOrNull(vm.form.operational.avgMonthlySalesVolume),
                    serviceAreas: splitCsv(vm.form.operational.serviceAreasText),
                    companyTieups: splitCsv(vm.form.operational.companyTieupsText)
                } : null,
                financial: vm.hasSection.financial ? {
                    upiAvailable: !!vm.form.financial.upiAvailable,
                    creditFacility: !!vm.form.financial.creditFacility,
                    sellingViaZiraat: !!vm.form.financial.sellingViaZiraat,
                    bankDetails: (vm.form.financial.bankDetails || []).map(function (bk) {
                        return {
                            bankName: trimOrNull(bk.bankName),
                            accountHolderName: trimOrNull(bk.accountHolderName),
                            accountNumber: trimOrNull(bk.accountNumber),
                            ifscCode: trimOrNull(bk.ifscCode),
                            branchName: trimOrNull(bk.branchName),
                            isActive: !!bk.isActive
                        };
                    })
                } : null,
                support: vm.hasSection.support ? {
                    advisorySupport: !!vm.form.support.advisorySupport,
                    fieldStaffAvailable: !!vm.form.support.fieldStaffAvailable,
                    fieldStaffCount: vm.form.support.fieldStaffCount != null && vm.form.support.fieldStaffCount !== '' ? parseInt(vm.form.support.fieldStaffCount, 10) : null,
                    deliveryRange: vm.form.support.deliveryRange != null && vm.form.support.deliveryRange !== '' ? parseInt(vm.form.support.deliveryRange, 10) : null,
                    computerAvailable: !!vm.form.support.computerAvailable,
                    afterSalesService: trimOrNull(vm.form.support.afterSalesService)
                } : null
            };

            userService.updateUserDetails(vm.userId, payload)
                .then(function () {
                    toastr.success('User details updated successfully.');
                    $state.go('user-view', { id: vm.userId });
                })
                .catch(function (response) {
                    var msg = (response && response.data && response.data.error) || 'Failed to update user details.';
                    toastr.error(msg);
                })
                .finally(function () {
                    vm.isSaving = false;
                });
        };

        function loadTehsilsForDistrict(stateName, districtName, preserveSelection) {
            var tehsils = (stateName && districtName && locationsJson[stateName] && locationsJson[stateName][districtName])
                ? locationsJson[stateName][districtName].slice()
                : [];
            if (preserveSelection && vm.form.business.tehsil && tehsils.indexOf(vm.form.business.tehsil) === -1) {
                tehsils.unshift(vm.form.business.tehsil);
            }
            vm.locationOptions.tehsils = tehsils;
            if (!preserveSelection) {
                vm.form.business.tehsil = '';
            }
        }

        function loadDistrictsForState(stateName, preserveSelection) {
            if (!stateName) {
                vm.locationOptions.districts = [];
                vm.locationOptions.tehsils = [];
                if (!preserveSelection) {
                    vm.form.business.district = '';
                    vm.form.business.tehsil = '';
                }
                return $q.when([]);
            }

            var stateObj = statesRaw.find(function (s) { return s.name === stateName; });
            var fallbackDistricts = locationsJson[stateName] ? Object.keys(locationsJson[stateName]) : [];

            var promise = stateObj
                ? $http.get('api/states-provinces/' + stateObj.id + '/districts').then(function (resp) {
                    var list = Array.isArray(resp.data) ? resp.data.map(function (d) { return d.name; }) : [];
                    return list.length > 0 ? list : fallbackDistricts;
                }).catch(function () {
                    return fallbackDistricts;
                })
                : $q.when(fallbackDistricts);

            return promise.then(function (districts) {
                var list = districts.slice();
                if (preserveSelection && vm.form.business.district && list.indexOf(vm.form.business.district) === -1) {
                    list.unshift(vm.form.business.district);
                }
                vm.locationOptions.districts = list;
                if (!preserveSelection) {
                    vm.form.business.district = '';
                    vm.form.business.tehsil = '';
                    vm.locationOptions.tehsils = [];
                } else {
                    loadTehsilsForDistrict(stateName, vm.form.business.district, true);
                }
                return list;
            });
        }

        vm.onStateChange = function () {
            loadDistrictsForState(vm.form.business.state, false);
        };

        vm.onDistrictChange = function () {
            loadTehsilsForDistrict(vm.form.business.state, vm.form.business.district, false);
        };

        function init() {
            vm.isLoading = true;
            $q.all([
                userService.getUserDetails(vm.userId),
                userService.getRoles(),
                userService.getVendors(),
                userService.getCustomerGroups(),
                $http.get('api/countries/IN/states-provinces').catch(function () { return { data: [] }; }),
                $http.get('_content/ECommerce.Module.Core/admin/user/locations.json').catch(function () { return { data: {} }; })
            ]).then(function (results) {
                var d = results[0].data || {};
                vm.roles = results[1].data || [];
                vm.vendors = results[2].data || [];
                vm.customerGroups = results[3].data || [];
                statesRaw = Array.isArray(results[4].data) ? results[4].data : [];
                locationsJson = (results[5] && results[5].data) || {};

                var stateNames = statesRaw.length > 0
                    ? statesRaw.map(function (s) { return s.name; })
                    : Object.keys(locationsJson);
                if (d.business && d.business.state && stateNames.indexOf(d.business.state) === -1) {
                    stateNames.unshift(d.business.state);
                }
                vm.locationOptions.states = stateNames;

                if (d.user) {
                    vm.form.user = {
                        fullName: d.user.fullName || '',
                        email: cleanDisplayEmail(d.user.email),
                        phoneNumber: d.user.phoneNumber || '',
                        vendorId: d.user.vendorId || null,
                        roleIds: d.user.roleIds || [],
                        customerGroupIds: d.user.customerGroupIds || []
                    };
                }
                if (d.profile) {
                    vm.form.profile = {
                        fullName: d.profile.fullName || '',
                        email: cleanDisplayEmail(d.profile.email),
                        phone: d.profile.phone || '',
                        age: d.profile.age || null,
                        gender: d.profile.gender || '',
                        profilePic: d.profile.profilePic || ''
                    };
                }
                if (d.vendor) {
                    vm.form.vendor = {
                        name: d.vendor.name || '',
                        email: cleanDisplayEmail(d.vendor.email),
                        status: d.vendor.status || 'Inactive',
                        rejectionReason: d.vendor.rejectionReason || ''
                    };
                }

                vm.hasSection.business = hasMeaningfulBusiness(d.business);
                if (vm.hasSection.business) {
                    vm.form.business = angular.copy(d.business);
                    vm.form.business.email = cleanDisplayEmail(vm.form.business.email);
                    loadDistrictsForState(vm.form.business.state, true);
                }

                vm.hasSection.licensing = hasMeaningfulLicensing(d.licensing);
                if (vm.hasSection.licensing) {
                    vm.form.licensing = {
                        gstNumber: d.licensing.gstNumber || '',
                        panNumber: d.licensing.panNumber || '',
                        licenses: (d.licensing.licenses || []).map(function (l) {
                            return {
                                id: l.id,
                                licenseType: l.licenseType || '',
                                licenseNumber: l.licenseNumber || '',
                                startDate: parseDate(l.startDate),
                                expiryDate: parseDate(l.expiryDate),
                                licenseDocument: l.licenseDocument ? angular.copy(l.licenseDocument) : { fileName: '', fileUrl: '' },
                                additionalDocuments: angular.copy(l.additionalDocuments || [])
                            };
                        })
                    };
                }

                vm.hasSection.operational = hasMeaningfulOperational(d.operational);
                if (vm.hasSection.operational) {
                    vm.form.operational = {
                        yearsInBusiness: d.operational.yearsInBusiness,
                        deliveryServiceAvailable: !!d.operational.deliveryServiceAvailable,
                        avgMonthlySalesVolume: d.operational.avgMonthlySalesVolume || '',
                        serviceAreasText: d.operational.deliveryServiceAvailable ? (d.operational.serviceAreas || []).join(', ') : '',
                        companyTieupsText: (d.operational.companyTieups || []).join(', ')
                    };
                }

                vm.hasSection.financial = hasMeaningfulFinancial(d.financial);
                if (vm.hasSection.financial) {
                    vm.form.financial = {
                        upiAvailable: !!d.financial.upiAvailable,
                        creditFacility: !!d.financial.creditFacility,
                        sellingViaZiraat: !!d.financial.sellingViaZiraat,
                        bankDetails: angular.copy(d.financial.bankDetails || [])
                    };
                }

                vm.hasSection.support = hasMeaningfulSupport(d.support);
                if (vm.hasSection.support) {
                    vm.form.support = angular.copy(d.support);
                    if (!vm.form.support.fieldStaffAvailable) {
                        vm.form.support.fieldStaffCount = 0;
                    }
                }
            }).catch(function () {
                toastr.error('Failed to load user details.');
            }).finally(function () {
                vm.isLoading = false;
            });
        }

        init();
    }
})();
